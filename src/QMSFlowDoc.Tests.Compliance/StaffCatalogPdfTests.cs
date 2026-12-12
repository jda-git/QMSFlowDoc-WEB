using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using PdfSharp.Pdf.IO;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Infrastructure.Services.Documents;
using QMSFlowDoc.Web.Services;

namespace QMSFlowDoc.Tests.Compliance;

public sealed partial class StaffPdfExportTests
{
    public static IEnumerable<object[]> CatalogKinds => new[]
    {
        new object[]{StaffPdfKind.COMPETENCY_CATALOG},
        new object[]{StaffPdfKind.AUTHORIZATION_CATALOG},
        new object[]{StaffPdfKind.TRAINING_TYPE_CATALOG}
    };

    [Theory][MemberData(nameof(CatalogKinds))]
    public async Task CatalogRequiresCurrentPrintPermission(StaffPdfKind kind)
    {
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ExportAsync(rp,new(kind,Guid.Empty)));
        Assert.Equal(0,renderer.Calls);
    }

    [Theory][MemberData(nameof(CatalogKinds))]
    public async Task CatalogRequiresReadEvenWhenPrintIsEnabled(StaffPdfKind kind)
    {
        await ChangeAsync(async db=>(await db.RolePermissions.SingleAsync(p=>p.RoleId==role&&p.Section=="Staff")).CanRead=false);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ExportAsync(ep,new(kind,Guid.Empty)));
        Assert.Equal(0,renderer.Calls);
    }

    [Theory][MemberData(nameof(CatalogKinds))]
    public async Task CatalogRejectsIndividualIdentifiersAndSilentlyIgnoredSearch(StaffPdfKind kind)
    {
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ExportAsync(ep,new(kind,staff)));
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ExportAsync(ep,new(kind,Guid.Empty,staff)));
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ExportAsync(ep,new(kind,Guid.Empty,Search:"persona")));
        Assert.Equal(0,renderer.Calls);
        await using var db=NewDb();Assert.Empty(await db.AuditLogs.ToListAsync());
    }

    [Theory][MemberData(nameof(CatalogKinds))]
    public async Task CatalogInactivityOptionIsExplicitAndAudited(StaffPdfKind kind)
    {
        await SeedCatalogHistoryAsync();
        var active=await service.ExportAsync(ep,new(kind,Guid.Empty));
        Assert.DoesNotContain(active.Report.Sections.SelectMany(s=>s.Fields),f=>f.Label.EndsWith("CAT-RETIRADO-QA"));
        Assert.Contains("solo definiciones activas",Text(active));
        var all=await service.ExportAsync(ep,new(kind,Guid.Empty,IncludeInactive:true));
        Assert.Contains(all.Report.Sections.SelectMany(s=>s.Fields),f=>f.Label.EndsWith("CAT-RETIRADO-QA"));
        Assert.Contains("definiciones activas e inactivas",Text(all));
        await using var db=NewDb();Assert.Contains(await db.AuditLogs.ToListAsync(),l=>l.Reason!.Contains("incluir entradas inactivas True"));
    }

    [Theory][MemberData(nameof(CatalogKinds))]
    public async Task CatalogDoesNotNeedDocumentsOrLeakPersonnelDossiers(StaffPdfKind kind)
    {
        await ChangeAsync(async db=>{var p=await db.RolePermissions.SingleAsync(p=>p.RoleId==role&&p.Section=="Documents");p.CanRead=false;p.CanPrint=false;});
        var r=await service.ExportAsync(ep,new(kind,Guid.Empty));var text=Text(r);
        Assert.Contains("sin expedientes nominales ni documentos anexos",text);
        Assert.DoesNotContain(subject.FullName,text);Assert.DoesNotContain("QA fin de alcance",text);
        Assert.DoesNotContain("EVIDENCIA-PER-QA",text);Assert.DoesNotContain(subject.PasswordHash!,text);
    }

    [Theory][MemberData(nameof(CatalogKinds))]
    public async Task CatalogRevocationDuringRenderingBlocksDelivery(StaffPdfKind kind)
    {
        var before=BusinessHash();
        renderer.Before=()=>ChangeAsync(async db=>(await db.RolePermissions.SingleAsync(p=>p.RoleId==role&&p.Section=="Staff")).CanPrint=false).GetAwaiter().GetResult();
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ExportAsync(ep,new(kind,Guid.Empty)));
        await using var db=NewDb();Assert.Empty(await db.AuditLogs.ToListAsync());
        Assert.NotEqual(before,BusinessHash()); // Only the deliberate permission change belongs to this test.
        Assert.Equal(2,await db.StaffAuthorizations.CountAsync());
    }

    [Theory][MemberData(nameof(CatalogKinds))]
    public async Task CatalogAuditFailureDoesNotMutateDefinitionsOrReturnFile(StaffPdfKind kind)
    {
        var before=BusinessHash();keys.Fail=true;
        await Assert.ThrowsAnyAsync<Exception>(()=>service.ExportAsync(ep,new(kind,Guid.Empty)));
        keys.Fail=false;Assert.Equal(before,BusinessHash());await using var db=NewDb();Assert.Empty(await db.AuditLogs.ToListAsync());
    }

    [Theory][MemberData(nameof(CatalogKinds))]
    public async Task CatalogModelsRenderAndPreserveAllBusinessRows(StaffPdfKind kind)
    {
        await SeedCatalogHistoryAsync();var before=BusinessHash();
        var r=await service.ExportAsync(ep,new(kind,Guid.Empty,IncludeInactive:true));
        using var stream=new MemoryStream(r.Bytes);using var pdf=PdfReader.Open(stream,PdfDocumentOpenMode.Import);
        Assert.True(pdf.PageCount>0);Assert.Equal(before,BusinessHash());
        await using var db=NewDb();var audit=await db.AuditLogs.SingleAsync();
        Assert.Equal("EXPORT_STAFF_PDF",audit.Action);Assert.Equal(Guid.Empty,audit.EntityId);
        Assert.Contains(Convert.ToHexString(SHA256.HashData(r.Bytes)),audit.Reason);
        Assert.Contains(r.SnapshotHash,audit.Reason);Assert.Contains(kind.ToString(),audit.Reason);
        Assert.Equal(exporter.Id,audit.UserId);Assert.Single(await db.AuditChainLinks.ToListAsync());
        if(Environment.GetEnvironmentVariable("QMS_STAFF_CATALOG_QA_DIR") is {} dir)
        {
            Directory.CreateDirectory(dir);
            var name=kind switch{StaffPdfKind.COMPETENCY_CATALOG=>"catalogo-competencias.pdf",StaffPdfKind.AUTHORIZATION_CATALOG=>"catalogo-autorizaciones.pdf",_=>"catalogo-tipos-formacion.pdf"};
            await File.WriteAllBytesAsync(Path.Combine(dir,name),r.Bytes);
        }
    }

    [Fact]
    public async Task CompetencyCatalogPreservesHistoricalAndFutureTemplatesAndSeparatesGeneralMethods()
    {
        await SeedCatalogHistoryAsync();var r=await service.ExportAsync(ep,new(StaffPdfKind.COMPETENCY_CATALOG,Guid.Empty));var text=Text(r);
        Assert.Contains("QA rúbrica histórica conservada",text);Assert.Contains("QA rúbrica futura",text);
        Assert.Contains("HISTÓRICA/NO VIGENTE",text);Assert.Contains("fecha de efecto futura",text);
        Assert.Contains("No consta un campo de fecha de aprobación",text);
        Assert.Equal(2,r.Report.Sections.Count);Assert.Contains("no son requisitos asignados",text);
        Assert.DoesNotContain("MET-RETIRADO-QA",text);
        r=await service.ExportAsync(ep,new(StaffPdfKind.COMPETENCY_CATALOG,Guid.Empty,IncludeInactive:true));Assert.Contains("MET-RETIRADO-QA",Text(r));
        var labels=r.Report.Sections[0].Fields.Where(f=>f.Label.StartsWith("Plantilla · COMP-QA")).Select(f=>f.Label).ToList();
        Assert.Equal(new[]{"Plantilla · COMP-QA · v1","Plantilla · COMP-QA · v2","Plantilla · COMP-QA · v3"},labels);
    }

    [Fact]
    public async Task AuthorizationCatalogDoesNotDropInactiveRequirementsOrInferIndefiniteValidity()
    {
        await SeedCatalogHistoryAsync();await ChangeAsync(async db=>(await db.AuthorizationCatalogs.SingleAsync(a=>a.Code=="AUT-QA")).ValidityMonths=null);
        var r=await service.ExportAsync(ep,new(StaffPdfKind.AUTHORIZATION_CATALOG,Guid.Empty));
        Assert.Contains("INACTIVA, revisar requisito",Text(r));Assert.Contains("Validez configurada No consta",Text(r));Assert.Contains("no se infiere vigencia indefinida",Text(r));
        Assert.DoesNotContain(r.Report.Sections.SelectMany(s=>s.Fields),f=>f.Label=="Definición de autorización · CAT-RETIRADO-QA");
    }

    [Fact]
    public async Task AuthorizationCatalogWarnsAboutInconsistentRequirementFlagsWithoutRepairingThem()
    {
        await ChangeAsync(async db=>(await db.AuthorizationCatalogs.SingleAsync()).RequiresCompetency=false);
        var r=await service.ExportAsync(ep,new(StaffPdfKind.AUTHORIZATION_CATALOG,Guid.Empty));Assert.Contains("hay requisitos vinculados aunque el indicador",Text(r));
        await ChangeAsync(async db=>{db.AuthorizationRequiredCompetencies.RemoveRange(await db.AuthorizationRequiredCompetencies.ToListAsync());(await db.AuthorizationCatalogs.SingleAsync()).RequiresCompetency=true;});
        r=await service.ExportAsync(ep,new(StaffPdfKind.AUTHORIZATION_CATALOG,Guid.Empty));Assert.Contains("se exige competencia pero no hay requisitos",Text(r));
    }

    [Theory][MemberData(nameof(CatalogKinds))]
    public async Task EmptyCatalogsHaveAnExplicitResult(StaffPdfKind kind)
    {
        await ChangeAsync(async db=>{foreach(var c in await db.CompetencyCatalogs.ToListAsync())c.IsActive=false;foreach(var a in await db.AuthorizationCatalogs.ToListAsync())a.IsActive=false;foreach(var t in await db.TrainingTypeCatalogs.ToListAsync())t.IsActive=false;});
        var r=await service.ExportAsync(ep,new(kind,Guid.Empty));Assert.Contains("No hay",Text(r));Assert.Contains("seleccionad",Text(r));
    }

    [Fact]
    public async Task CatalogWithLongRubricKeepsLastFieldWithoutUiLimit()
    {
        await ChangeAsync(async db=>(await db.CompetencyEvalTemplates.SingleAsync()).RubricJson=string.Join("\n",Enumerable.Range(0,150).Select(i=>"QA-CRITERIO-"+i.ToString("D3")+": valoración a conservar")));
        var r=await service.ExportAsync(ep,new(StaffPdfKind.COMPETENCY_CATALOG,Guid.Empty));
        Assert.Contains("QA-CRITERIO-149",Text(r));using var stream=new MemoryStream(r.Bytes);using var pdf=PdfReader.Open(stream,PdfDocumentOpenMode.Import);Assert.True(pdf.PageCount>=3);
    }

    private async Task SeedCatalogHistoryAsync()
    {
        await ChangeAsync(async db=>
        {
            var c=await db.CompetencyCatalogs.SingleAsync();
            var retired=new CompetencyCatalog{Code="CAT-RETIRADO-QA",Name="Competencia retirada de simulacro",IsActive=false,Area="ANALITICA",Description="Histórico QA, no habilita",CreatedByUserId=exporter.Id};db.CompetencyCatalogs.Add(retired);
            db.CompetencyEvalTemplates.AddRange(new(){CompetencyId=c.Id,Version=2,Title="Plantilla histórica QA",RubricJson="{\"criterio\":\"QA rúbrica histórica conservada\"}",IsActive=false,EffectiveFrom=DateTime.UtcNow.AddYears(-2),ObsoleteFrom=DateTime.UtcNow.AddYears(-1),ApprovedByUserId=exporter.Id},new(){CompetencyId=c.Id,Version=3,Title="Plantilla futura QA",RubricJson="{\"criterio\":\"QA rúbrica futura\"}",EffectiveFrom=DateTime.UtcNow.AddDays(10),ApprovedByUserId=Guid.Empty});
            db.CompetencyAssessmentMethods.Add(new(){Code="MET-RETIRADO-QA",Name="Método retirado de simulacro",IsActive=false});
            var a=await db.AuthorizationCatalogs.Include(a=>a.RequiredCompetencies).SingleAsync();
            a.RequiredCompetencies.Add(new(){CompetencyId=retired.Id});
            db.AuthorizationCatalogs.Add(new(){Code="CAT-RETIRADO-QA",Name="Definición retirada de simulacro",IsActive=false,RequiresCompetency=true});
            db.TrainingTypeCatalogs.Add(new(){Code="CAT-RETIRADO-QA",Name="Tipo retirado de simulacro",IsActive=false});
        });
    }
}
