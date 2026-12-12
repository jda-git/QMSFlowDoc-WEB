using System.Security.Cryptography;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.DocumentStorage;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Infrastructure.Services.Documents;
using QMSFlowDoc.Web.Components.Pages;
using QMSFlowDoc.Web.Controllers;
using QMSFlowDoc.Web.Services;

namespace QMSFlowDoc.Tests.Compliance;

public sealed partial class SupplierQualificationTests
{
    private readonly EvidenceStorage files = new();

    [Fact]
    public async Task FormAndHistoryRenderDocumentSelectionAndViewerServesRecordedPdf()
    {
        using var original = new PdfDocument();
        original.AddPage();
        using var stream = new MemoryStream();
        original.Save(stream, false);
        var v = await AddEvidenceAsync(stream.ToArray());
        var draft = await SaveAsync(ManagedForm(v.Id));
        await ConfirmAsync(draft);
        var model = SupplierQualificationService.Data(draft);
        var options = await service.DocumentEvidenceOptionsAsync(qp);

        await using var provider = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());
        async Task<string> Render(bool readOnly) => await renderer.Dispatcher.InvokeAsync(async () =>
            System.Net.WebUtility.HtmlDecode((await renderer.RenderComponentAsync<SupplierEvidenceEditor>(ParameterView.FromDictionary(
                new Dictionary<string, object?> { ["Model"] = model, ["Options"] = options, ["ReadOnly"] = readOnly, ["AssessmentId"] = draft.Id }))).ToHtmlString()));
        var editor = await Render(false);
        Assert.Contains("PROV-EVIDENCIA-QA · Dossier ficticio · v1.0", editor);
        Assert.Contains("Este PDF incluye también la valoración técnica y la revisión de Calidad", editor);
        Assert.DoesNotContain("-hash", editor);
        var history = await Render(true);
        Assert.Contains($"/api/supplier-assessments/{draft.Id}/evidence/technical", history);

        var controller = new SupplierEvidenceController(service, new PdfWatermarkService(), NullLogger<SupplierEvidenceController>.Instance)
        {
            ControllerContext = new() { HttpContext = new DefaultHttpContext { User = qp } }
        };
        var output = Assert.IsType<FileContentResult>(await controller.ViewEvidence(draft.Id, "dossier"));
        Assert.Equal("application/pdf", output.ContentType);
        using var pdf = PdfReader.Open(new MemoryStream(output.FileContents), PdfDocumentOpenMode.Import);
        Assert.Equal(1, pdf.PageCount);
        Assert.Equal(stream.ToArray(), files.Bytes[v.LocalFilePath!]);
    }

    [Fact]
    public async Task OnePdfCoversThreeSlotsAndHistoryRetainsItsExactVersion()
    {
        var v = await AddEvidenceAsync();
        var form = ManagedForm(v.Id);
        form.DossierPdf!.Sha256 = new string('0', 64);
        form.TechnicalReviewPdf!.LocationInPdf = "Página 2";
        var record = await SaveAsync(form);
        var stored = SupplierQualificationService.Data(record);
        Assert.All(SupplierQualificationService.EvidenceSlots(stored), slot =>
        {
            Assert.Equal(v.Id, slot.Pdf!.VersionId);
            Assert.Equal(v.Sha256, slot.Pdf.Sha256);
            Assert.Empty(slot.External.Code);
        });
        Assert.Equal("Página 2", stored.TechnicalReviewPdf!.LocationInPdf);
        Assert.Empty(SupplierQualificationService.EvidenceIssues(stored));
        await ConfirmAsync(record);
        Assert.Equal(1, files.Reads);
        var next = await ReplaceEvidenceAsync(v);
        Assert.Equal(next.Id, Assert.Single(await service.DocumentEvidenceOptionsAsync(qp)).Id);
        var historical = await service.OpenDocumentEvidenceAsync(qp, record.Id, "technical");
        Assert.Equal("1.0", historical.Version);
        Assert.Equal(files.Bytes[v.LocalFilePath!], historical.Bytes);
        Assert.True(historical.Historical);
        await ChangeAsync(async db => (await db.Documents.SingleAsync()).IsDeleted = true);
        Assert.Empty(await service.DocumentEvidenceOptionsAsync(qp));
        Assert.Equal("1.0", (await service.OpenDocumentEvidenceAsync(qp, record.Id, "quality")).Version);
        await using var check = NewDb();
        Assert.Equal(2, await check.AuditLogs.CountAsync(a => a.Action == "VIEW_SUPPLIER_EVIDENCE" && a.EntityId == record.Id));
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("altered")]
    [InlineData("superseded")]
    [InlineData("permission")]
    public async Task InvalidManagedEvidenceCannotConfirm(string condition)
    {
        var v = await AddEvidenceAsync();
        var record = await SaveAsync(ManagedForm(v.Id));
        switch (condition)
        {
            case "missing": files.Bytes.Remove(v.LocalFilePath!); break;
            case "altered": files.Bytes[v.LocalFilePath!] = "%PDF-altered"u8.ToArray(); break;
            case "superseded": await ReplaceEvidenceAsync(v); break;
            case "permission":
                await ChangeAsync(async db => (await db.RolePermissions.SingleAsync(p => p.Section == "Documents")).CanRead = false);
                break;
        }
        if (condition == "permission")
        {
            Assert.Empty(await service.DocumentEvidenceOptionsAsync(qp));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => ConfirmAsync(record));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.OpenDocumentEvidenceAsync(qp, record.Id, "dossier"));
        }
        else
        {
            var error = await Assert.ThrowsAsync<DocumentWorkflowException>(() => ConfirmAsync(record));
            Assert.Contains("Dossier de cualificación:", error.Message);
        }
        var scope = await ScopeAsync(record.Id);
        Assert.Null(scope.CurrentAssessmentId);
        Assert.Equal(SupplierQualificationStatus.DRAFT, Assert.Single(scope.Assessments).Status);
    }

    [Fact]
    public async Task MixedSourcesWorkAndViewerOnlyOpensAuthorizedLinkedPdf()
    {
        var v = await AddEvidenceAsync();
        var p = Form();
        p.DossierPdf = new() { VersionId = v.Id };
        var draft = await SaveAsync(p);
        await ConfirmAsync(draft);
        Assert.Equal("DOSSIER-QA", SupplierQualificationService.Data(draft).TechnicalReview.Code);
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.OpenDocumentEvidenceAsync(qp, draft.Id, "technical"));
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.OpenDocumentEvidenceAsync(qp, draft.Id, v.Id.ToString()));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.OpenDocumentEvidenceAsync(tp, draft.Id, "dossier"));
        files.Bytes[v.LocalFilePath!] = "%PDF-altered"u8.ToArray();
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.OpenDocumentEvidenceAsync(qp, draft.Id, "dossier"));
    }

    [Fact]
    public async Task DraftDocumentsAreIneligibleAndMissingEvidenceNamesItsSlot()
    {
        var v = await AddEvidenceAsync();
        await ChangeAsync(async db => (await db.Documents.SingleAsync()).Status = DocumentStatus.DRAFT);
        Assert.Empty(await service.DocumentEvidenceOptionsAsync(qp));
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => SaveAsync(ManagedForm(v.Id)));
        var p = Form();
        p.QualityReview = new();
        Assert.Contains("Revisión de Calidad", Assert.Single(SupplierQualificationService.EvidenceIssues(p)));
        var draft = await SaveAsync(p);
        Assert.Contains("Revisión de Calidad", (await Assert.ThrowsAsync<DocumentWorkflowException>(() => ConfirmAsync(draft))).Message);
    }

    private SupplierQualificationData ManagedForm(Guid id)
    {
        var p = Form();
        p.DossierPdf = new() { VersionId = id };
        p.TechnicalReviewPdf = new() { VersionId = id };
        p.QualityReviewPdf = new() { VersionId = id };
        return p;
    }

    private async Task<DocumentVersion> AddEvidenceAsync(byte[]? bytes = null)
    {
        var d = new Document { Id = Guid.NewGuid(), DocCode = "PROV-EVIDENCIA-QA", Title = "Dossier ficticio", Status = DocumentStatus.APPROVED };
        var v = PdfVersion(d.Id, "1.0", bytes ?? "%PDF-original"u8.ToArray());
        await ChangeAsync(db =>
        {
            db.RolePermissions.Add(new() { RoleId = role, Section = "Documents", CanRead = true });
            db.Documents.Add(d);
            db.DocumentVersions.Add(v);
            return Task.CompletedTask;
        });
        return v;
    }

    private async Task<DocumentVersion> ReplaceEvidenceAsync(DocumentVersion original)
    {
        var next = PdfVersion(original.DocumentId, "2.0", "%PDF-successor"u8.ToArray());
        await ChangeAsync(async db =>
        {
            (await db.DocumentVersions.SingleAsync(v => v.Id == original.Id)).IsCurrent = false;
            db.DocumentVersions.Add(next);
        });
        return next;
    }

    private DocumentVersion PdfVersion(Guid documentId, string label, byte[] bytes)
    {
        var id = Guid.NewGuid();
        var path = id.ToString("N") + ".pdf";
        files.Bytes.Add(path, bytes);
        return new()
        {
            Id = id, DocumentId = documentId, VersionLabel = label, MimeType = "application/pdf", LocalFilePath = path,
            Sha256 = Convert.ToHexString(SHA256.HashData(bytes)), IsCurrent = true, ApprovedByUserId = quality.Id,
            ApprovalDate = DateTime.UtcNow.AddDays(-2), EffectiveFrom = DateTime.UtcNow.AddDays(-1)
        };
    }

    private sealed class EvidenceStorage : IDocumentStorageService
    {
        public Dictionary<string, byte[]> Bytes { get; } = [];
        public int Reads { get; private set; }
        public Task<Stream> ReadFileAsync(string path, CancellationToken ct = default)
        {
            Reads++;
            return Bytes.TryGetValue(path, out var bytes)
                ? Task.FromResult<Stream>(new MemoryStream(bytes, writable: false))
                : throw new FileNotFoundException();
        }
        public Task<DocumentStorageResult> SaveFileAsync(Stream s, string name, string sub, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<bool> ArchiveFileAsync(string path, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<bool> FileExistsAsync(string path, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<string> CalculateHashAsync(string path, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<string> CopyToLocalTempAsync(string path, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<FileMetadata?> GetMetadataAsync(string path, CancellationToken ct = default) => throw new NotSupportedException();
        public Task CreateFolderStructureAsync(CancellationToken ct = default) => throw new NotSupportedException();
    }
}
