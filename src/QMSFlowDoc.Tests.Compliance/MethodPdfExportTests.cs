using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PdfSharp.Pdf.IO;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Infrastructure.Auditing;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Infrastructure.Services.Identity;
using QMSFlowDoc.Web.Services;

namespace QMSFlowDoc.Tests.Compliance;

public sealed class MethodPdfExportTests : IDisposable
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private readonly DbContextOptions<QmsDbContext> options;
    private readonly QmsDbContext identity;
    private readonly UserManager<ApplicationUser> users;
    private readonly Keys keys = new(); private readonly Renderer renderer = new();
    private readonly Guid actor = Guid.NewGuid(), reader = Guid.NewGuid(), role = Guid.NewGuid();
    private readonly Guid method = Guid.NewGuid(), other = Guid.NewGuid(), version = Guid.NewGuid(), oldVersion = Guid.NewGuid(), otherVersion = Guid.NewGuid(), check = Guid.NewGuid(), sibling = Guid.NewGuid(), otherCheck = Guid.NewGuid(), uncertainty = Guid.NewGuid(), otherUncertainty = Guid.NewGuid();
    private readonly Guid procedure = Guid.NewGuid(), report = Guid.NewGuid(), evidence = Guid.NewGuid(), uncertaintyEvidence = Guid.NewGuid();
    private readonly ClaimsPrincipal principal, readPrincipal;
    private readonly MethodPdfExportService service;
    public MethodPdfExportTests()
    {
        connection.Open(); options = new DbContextOptionsBuilder<QmsDbContext>().UseSqlite(connection).Options; identity = new(options,keys); identity.Database.EnsureCreated();
        users = new(new UserStore<ApplicationUser,ApplicationRole,QmsDbContext,Guid>(identity),Options.Create(new IdentityOptions()),new PasswordHasher<ApplicationUser>(),[],[],new UpperInvariantLookupNormalizer(),new IdentityErrorDescriber(),null!,NullLogger<UserManager<ApplicationUser>>.Instance);
        foreach (var id in new[] { actor,reader }) Assert.True(users.CreateAsync(new() { Id = id, UserName = "qa-"+id, FullName = "Emisor actual SIMULACRO", IsActive = true },"Only-QA-NotReal123!").GetAwaiter().GetResult().Succeeded);
        var rr = Guid.NewGuid(); identity.Roles.AddRange(new() { Id = role, Name = "Métodos QA", NormalizedName = "METODOS QA" },new() { Id = rr, Name = "Lector QA", NormalizedName = "LECTOR QA" });
        identity.UserRoles.AddRange(new() { UserId = actor, RoleId = role },new() { UserId = reader, RoleId = rr });
        identity.RolePermissions.AddRange(new() { RoleId = role, Section = "Methods", CanRead = true, CanPrint = true },new() { RoleId = rr, Section = "Methods", CanRead = true });
        identity.SystemSettings.Add(new() { Key = "Laboratory.OrganizationName", Value = "LABORATORIO QA - SIMULACRO" });
        identity.Documents.AddRange(new() { Id = procedure, DocCode = "PNT-CITO-QA", Title = "TITULO-PNT-QA", Status = DocumentStatus.APPROVED },new() { Id = report, DocCode = "INF-VAL-QA", Title = "TITULO-INFORME-QA", Status = DocumentStatus.OBSOLETE, IsDeleted = true },new() { Id = evidence, DocCode = "EVIDENCIA-PARAM-QA", Title = "TITULO-EVIDENCIA-QA", Status = DocumentStatus.DRAFT },new() { Id = uncertaintyEvidence, DocCode = "EVIDENCIA-U-QA", Title = "TITULO-INCERTIDUMBRE-QA", Status = DocumentStatus.APPROVED });
        identity.Methods.AddRange(new() { Id = method, Code = "CITO-QA", Name = "Subpoblaciones SIMULACRO", Category = "CATEGORIA-QA", RegulatoryClassification = MethodRegulatoryClassification.CE_IVD_VERIFICATION, ResultType = ExaminationResultType.QUANTITATIVE, IntendedUse = "USO-CLINICO-QA", SpecimenTypes = "MUESTRAS-QA", Measurands = "MAGNITUDES-QA", MeasurementRange = "RANGO-METODO-QA", ClinicalDecisionLimits = "LIMITES-CLINICOS-QA", PreAnalyticalRequirements = "PREANALITICA-QA", EquipmentConfiguration = "CONFIGURACION-QA", PanelDescription = "PANEL-QA", DataAnalysisProcedure = "GATING-QA", Limitations = "LIMITACIONES-QA", Status = MethodStatus.ACTIVE, CurrentVersion = "ETIQUETA-TEXTO-GUARDADA-QA", EffectiveDate = new(2026,9,1), DocumentId = procedure, Notes = "NOTAS-METODO-QA", ReviewDueDate = new(2027,9,1), CreatedAt = new(2026,1,1), UpdatedAt = new(2026,10,1) },new() { Id = other, Code = "OTRO-QA", Name = "OTRO-METODO-PRIVADO-QA", Status = MethodStatus.OBSOLETE, IntendedUse = "USO-AJENO-QA", RegulatoryClassification = MethodRegulatoryClassification.IN_HOUSE_VALIDATION });
        identity.MethodVersions.AddRange(new() { Id = version, MethodId = method, Version = "1.0", Status = "APPROVED", ChangeDescription = "CAMBIO-VERSION-QA", DocumentPath = "RUTA-TECNICA-VERSION-PRIVADA", Manufacturer = "FABRICANTE-QA", InstructionsForUseVersion = "IFU-QA", EvaluationScope = "ALCANCE-ESTUDIO-QA", AcceptanceCriteria = "CRITERIOS-ESTUDIO-QA", StudyDesign = "DISENO-ESTUDIO-QA", DataSources = "FUENTES-ESTUDIO-QA", ValidationReportDocumentId = report, CreatedBy = "AUTOR-DECLARADO-QA", CreatedAt = new(2026,2,1), ApprovedBy = "APROBADOR-DECLARADO-QA", ApprovedAt = new(2026,9,1) },new() { Id = oldVersion, MethodId = method, Version = "0.1", Status = "OBSOLETE", EvaluationScope = "ALCANCE-HISTORICO-QA", CreatedAt = new(2026,1,1) },new() { Id = otherVersion, MethodId = other, Version = "1.0", EvaluationScope = "ESTUDIO-AJENO-QA" });
        identity.MethodValidations.AddRange(new() { Id = check, MethodVersionId = version, Parameter = "PARAMETRO-QA", Characteristic = MethodValidationCharacteristic.PRECISION, Result = "RESULTADO-GUARDADO-QA", ExperimentCount = 20, AcceptanceCriteria = "CRITERIO-PARAM-QA", StudyDesign = "DISENO-PARAM-QA", SampleDescription = "MUESTRAS-PARAM-QA", DataSources = "FUENTES-PARAM-QA", Conclusion = "CUMPLE", EvidenceDocumentId = evidence, ReportPath = "RUTA-TECNICA-PARAM-PRIVADA", Notes = "NOTAS-PARAM-QA" },new() { Id = sibling, MethodVersionId = version, Parameter = "PARAMETRO-HERMANO-QA", Result = "HERMANO-RESULTADO-QA" },new() { Id = Guid.NewGuid(), MethodVersionId = oldVersion, Parameter = "PARAMETRO-HISTORICO-QA", Result = "HISTORICO-RESULTADO-QA" },new() { Id = otherCheck, MethodVersionId = otherVersion, Parameter = "PARAMETRO-AJENO-QA", Result = "AJENO-RESULTADO-QA" });
        identity.MeasurementUncertainties.AddRange(new() { Id = uncertainty, MethodId = method, AnalyteName = "CD4-SIMULACRO", Value = 0.12345678901234566, Unit = "%", CoverageFactor = 2.1, ConfidenceLevel = "95% declarado QA", EstimatedDate = new(2026,9,2), MeasurementRange = "RANGO-U-QA", DataPeriodStart = new(2026,1,1), DataPeriodEnd = new(2026,6,30), DataSources = "FUENTES-U-QA", CalculationMethod = "CALCULO-U-QA", ClinicalUse = "USO-U-QA", EvidenceDocumentId = uncertaintyEvidence, ReviewDueDate = new(2027,9,2), Notes = "NOTAS-U-QA" },new() { Id = otherUncertainty, MethodId = other, AnalyteName = "INCERTIDUMBRE-AJENA-QA" });
        identity.MethodAuthorizations.Add(new() { Id = Guid.NewGuid(), MethodId = method, UserId = reader, UserName = "AUTORIZACION-NOMINAL-PRIVADA-QA" });
        identity.MethodReagents.Add(new() { Id = Guid.NewGuid(), MethodId = method, ReagentId = Guid.NewGuid(), ReagentName = "REACTIVO-ASOCIADO-PRIVADO-QA" });
        identity.SaveChanges(); principal = Principal(actor); readPrincipal = Principal(reader);
        var factory = new Factory(options,keys); service = new(factory,new(factory,new PermissionService(identity,null!,users)),renderer);
    }
    public static TheoryData<MethodPdfKind> Kinds => new() { MethodPdfKind.LIST, MethodPdfKind.DOSSIER, MethodPdfKind.VERSION, MethodPdfKind.VALIDATION, MethodPdfKind.UNCERTAINTY };
    [Theory][MemberData(nameof(Kinds))] public async Task RequiresReadPrintAndRejectsForgedAdmin(MethodPdfKind kind)
    {
        var forged = new ClaimsPrincipal(new ClaimsIdentity(readPrincipal.Claims.Append(new Claim(ClaimTypes.Role,"Administrador")),"QA"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(forged,Request(kind))); await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(new ClaimsPrincipal(),Request(kind)));
        await Change(async db => (await db.RolePermissions.SingleAsync(p => p.RoleId == role)).CanRead = false); await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(principal,Request(kind))); Assert.Equal(0,renderer.Calls);
    }
    [Theory][MemberData(nameof(Kinds))] public async Task RevocationDuringRenderBlocksDelivery(MethodPdfKind kind)
    {
        renderer.Before = () => Change(async db => (await db.RolePermissions.SingleAsync(p => p.RoleId == role)).CanPrint = false).GetAwaiter().GetResult(); await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ExportAsync(principal,Request(kind))); Assert.Equal(0,Count());
    }
    [Theory][MemberData(nameof(Kinds))] public async Task AuditFailureDoesNotDeliverOrChangeSource(MethodPdfKind kind)
    {
        var before = BusinessHash(); keys.Fail = true; await Assert.ThrowsAnyAsync<Exception>(() => service.ExportAsync(principal,Request(kind))); keys.Fail = false; Assert.Equal(before,BusinessHash()); Assert.Equal(0,Count());
    }
    [Theory][MemberData(nameof(Kinds))] public async Task ExportIsReadOnlyAuditedAndRenders(MethodPdfKind kind)
    {
        await AllowDocuments(); var before = BusinessHash(); var r = await service.ExportAsync(principal,Request(kind)); Assert.Equal(before,BusinessHash());
        using var stream = new MemoryStream(r.Bytes); using var pdf = PdfReader.Open(stream,PdfDocumentOpenMode.Import); Assert.True(pdf.PageCount > 0);
        await using var db = Db(); var a = await db.AuditLogs.SingleAsync(); Assert.Equal("EXPORT_METHOD_PDF",a.Action); Assert.Equal(kind switch { MethodPdfKind.LIST => Guid.Empty, MethodPdfKind.VERSION => version, MethodPdfKind.VALIDATION => check, MethodPdfKind.UNCERTAINTY => uncertainty, _ => method },a.EntityId); Assert.Contains(r.SnapshotHash,a.Reason); Assert.Contains(Convert.ToHexString(SHA256.HashData(r.Bytes)),a.Reason); Assert.True((await AuditChainIntegrityService.VerifyAsync(db,keys)).IsValid);
        if (Environment.GetEnvironmentVariable("QMS_METHOD_PDF_QA_DIR") is { } dir) { Directory.CreateDirectory(dir); await File.WriteAllBytesAsync(Path.Combine(dir,"metodos-"+kind.ToString().ToLowerInvariant()+".pdf"),r.Bytes); }
    }
    [Fact] public async Task InactiveLockedAndLockDuringRenderAreBlocked()
    {
        await Change(async db => (await db.Users.SingleAsync(u => u.Id == actor)).IsActive = false); await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(principal,Request(MethodPdfKind.DOSSIER)));
        await Change(async db => { var u = await db.Users.SingleAsync(u => u.Id == actor); u.IsActive = true; u.LockoutEnabled = true; u.LockoutEnd = DateTimeOffset.UtcNow.AddHours(1); }); await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(principal,Request(MethodPdfKind.DOSSIER)));
        await Change(async db => (await db.Users.SingleAsync(u => u.Id == actor)).LockoutEnd = null);
        renderer.Before = () => Change(async db => (await db.Users.SingleAsync(u => u.Id == actor)).LockoutEnd = DateTimeOffset.UtcNow.AddHours(1)).GetAwaiter().GetResult(); await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportAsync(principal,Request(MethodPdfKind.DOSSIER))); Assert.Equal(0,Count());
    }
    [Fact] public async Task DossierPreservesAllFunctionalFieldsAndHistoryWithoutTechnicalPathsOrOtherModules()
    {
        var t = Text(await service.ExportAsync(principal,Request(MethodPdfKind.DOSSIER)));
        foreach (var s in new[] { "CATEGORIA-QA","USO-CLINICO-QA","MUESTRAS-QA","MAGNITUDES-QA","RANGO-METODO-QA","LIMITES-CLINICOS-QA","PREANALITICA-QA","CONFIGURACION-QA","PANEL-QA","GATING-QA","LIMITACIONES-QA","ETIQUETA-TEXTO-GUARDADA-QA","NOTAS-METODO-QA","CAMBIO-VERSION-QA","FABRICANTE-QA","IFU-QA","ALCANCE-ESTUDIO-QA","CRITERIOS-ESTUDIO-QA","DISENO-ESTUDIO-QA","FUENTES-ESTUDIO-QA","AUTOR-DECLARADO-QA","APROBADOR-DECLARADO-QA","ALCANCE-HISTORICO-QA","PARAMETRO-HISTORICO-QA","PARAMETRO-QA","RESULTADO-GUARDADO-QA","Experimentos registrados: 20","CRITERIO-PARAM-QA","DISENO-PARAM-QA","MUESTRAS-PARAM-QA","FUENTES-PARAM-QA","Conclusión guardada: CUMPLE","NOTAS-PARAM-QA","CD4-SIMULACRO","0.12345678901234566","k guardado: 2.1","95% declarado QA","RANGO-U-QA","FUENTES-U-QA","CALCULO-U-QA","USO-U-QA","NOTAS-U-QA","30/06/2026","02/09/2027",procedure.ToString(),report.ToString(),evidence.ToString(),uncertaintyEvidence.ToString() }) Assert.Contains(s,t);
        foreach (var s in new[] { "OTRO-METODO-PRIVADO-QA","ESTUDIO-AJENO-QA","PARAMETRO-AJENO-QA","INCERTIDUMBRE-AJENA-QA","RUTA-TECNICA-VERSION-PRIVADA","RUTA-TECNICA-PARAM-PRIVADA","AUTORIZACION-NOMINAL-PRIVADA-QA","REACTIVO-ASOCIADO-PRIVADO-QA","PasswordHash","RowVersion" }) Assert.DoesNotContain(s,t);
    }
    [Fact] public async Task VersionContainsOnlyOwnStudyAndParametersNotHistoricalOrUncertaintyOrParentScope()
    {
        await AllowDocuments(); var t = Text(await service.ExportAsync(principal,Request(MethodPdfKind.VERSION)));
        foreach (var s in new[] { "ALCANCE-ESTUDIO-QA","PARAMETRO-QA","PARAMETRO-HERMANO-QA","TITULO-INFORME-QA","TITULO-EVIDENCIA-QA" }) Assert.Contains(s,t);
        foreach (var s in new[] { "ALCANCE-HISTORICO-QA","PARAMETRO-HISTORICO-QA","CD4-SIMULACRO","USO-CLINICO-QA","TITULO-PNT-QA","TITULO-INCERTIDUMBRE-QA" }) Assert.DoesNotContain(s,t);
    }
    [Fact] public async Task ValidationContainsOnlyMinimalParentContextAndOwnEvidence()
    {
        await AllowDocuments(); var t = Text(await service.ExportAsync(principal,Request(MethodPdfKind.VALIDATION)));
        Assert.Contains("PARAMETRO-QA",t); Assert.Contains("TITULO-EVIDENCIA-QA",t); Assert.Contains(version.ToString(),t);
        foreach (var s in new[] { "USO-CLINICO-QA","ALCANCE-ESTUDIO-QA","AUTOR-DECLARADO-QA","APROBADOR-DECLARADO-QA","PARAMETRO-HERMANO-QA","PARAMETRO-HISTORICO-QA","CD4-SIMULACRO","TITULO-INFORME-QA","TITULO-PNT-QA","TITULO-INCERTIDUMBRE-QA" }) Assert.DoesNotContain(s,t);
    }
    [Fact] public async Task UncertaintyDoesNotInferVersionOrRecalculateUnitsConfidenceOrValues()
    {
        await AllowDocuments(); var t = Text(await service.ExportAsync(principal,Request(MethodPdfKind.UNCERTAINTY)));
        Assert.Contains("0.12345678901234566",t); Assert.Contains("95% declarado QA",t); Assert.Contains("TITULO-INCERTIDUMBRE-QA",t); Assert.Contains("registro solo enlaza al método",t); Assert.Contains("sin redondeo adicional",t);
        foreach (var s in new[] { "ALCANCE-ESTUDIO-QA","ETIQUETA-TEXTO-GUARDADA-QA","USO-CLINICO-QA","TITULO-EVIDENCIA-QA","TITULO-PNT-QA","TITULO-INFORME-QA","PARAMETRO-QA" }) Assert.DoesNotContain(s,t);
    }
    [Fact] public async Task DocumentsNeedBothReadAndPrintAndHistoricalReferencesRemainExplicit()
    {
        var t = Text(await service.ExportAsync(principal,Request(MethodPdfKind.DOSSIER))); Assert.Contains("Metadatos omitidos",t); Assert.DoesNotContain("TITULO-INFORME-QA",t);
        await AllowDocuments(false); Assert.DoesNotContain("TITULO-INFORME-QA",Text(await service.ExportAsync(principal,Request(MethodPdfKind.DOSSIER))));
        await Change(async db => (await db.RolePermissions.SingleAsync(p => p.Section == "Documents")).CanPrint = true); t = Text(await service.ExportAsync(principal,Request(MethodPdfKind.DOSSIER))); Assert.Contains("TITULO-INFORME-QA",t); Assert.Contains("estado actual: OBSOLETE; papelera: Sí",t); Assert.Contains("estado actual: DRAFT",t);
    }
    [Fact] public async Task DocumentRevocationDuringRenderBlocksDelivery()
    {
        await AllowDocuments(); renderer.Before = () => Change(async db => (await db.RolePermissions.SingleAsync(p => p.Section == "Documents")).CanRead = false).GetAwaiter().GetResult(); await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ExportAsync(principal,Request(MethodPdfKind.DOSSIER))); Assert.Equal(0,Count());
    }
    [Fact] public async Task CrossMethodAndCrossVersionRecordsRejected()
    {
        foreach (var q in new[] { new MethodPdfRequest(MethodPdfKind.VERSION,method,otherVersion),new(MethodPdfKind.VALIDATION,method,version,otherCheck),new(MethodPdfKind.VALIDATION,method,oldVersion,check),new(MethodPdfKind.UNCERTAINTY,method,RecordId:otherUncertainty),new(MethodPdfKind.DOSSIER,Guid.NewGuid()) }) await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ExportAsync(principal,q)); Assert.Equal(0,renderer.Calls);
    }
    [Fact] public async Task InvalidScopesRejectedBeforeRender()
    {
        foreach (var q in new[] { new MethodPdfRequest((MethodPdfKind)99),new(MethodPdfKind.LIST,method),new(MethodPdfKind.DOSSIER),new(MethodPdfKind.DOSSIER,method,version),new(MethodPdfKind.VERSION,method),new(MethodPdfKind.VERSION,method,version,check),new(MethodPdfKind.VALIDATION,method,version),new(MethodPdfKind.UNCERTAINTY,method,version,uncertainty),new(MethodPdfKind.UNCERTAINTY,Guid.Empty,RecordId:uncertainty) }) await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ExportAsync(principal,q)); Assert.Equal(0,renderer.Calls);
    }
    [Fact] public async Task UnknownConclusionsAndStatusesAreNotPromotedOrInterpretedAsApproved()
    {
        await Change(async db => { (await db.MethodVersions.SingleAsync(v => v.Id == version)).Status = "LEGACY-UNKNOWN-QA"; (await db.MethodValidations.SingleAsync(c => c.Id == check)).Conclusion = "TEXTO-DUDOSO-QA"; });
        var t = Text(await service.ExportAsync(principal,Request(MethodPdfKind.VERSION))); Assert.Contains("LEGACY-UNKNOWN-QA",t); Assert.Contains("Conclusión guardada: TEXTO-DUDOSO-QA",t); Assert.Contains("ni convierte la conclusión en aprobación",t);
    }
    [Theory][InlineData(MethodRegulatoryClassification.CE_IVD_VERIFICATION,"CE-IVD: verificación local")][InlineData(MethodRegulatoryClassification.IN_HOUSE_VALIDATION,"In-house: validación")][InlineData(MethodRegulatoryClassification.MODIFIED_CE_IVD_VALIDATION,"CE-IVD modificado: validación")][InlineData(MethodRegulatoryClassification.NOT_CLASSIFIED,"NOT_CLASSIFIED")]
    public async Task StoredClassificationPreservedWithoutInferringScientificCompliance(MethodRegulatoryClassification classification,string expected)
    {
        await Change(async db => (await db.Methods.SingleAsync(m => m.Id == method)).RegulatoryClassification = classification); var t = Text(await service.ExportAsync(principal,Request(MethodPdfKind.DOSSIER))); Assert.Contains(expected,t); Assert.Contains("no conformidad científica/regulatoria comprobada",t);
    }
    [Fact] public async Task ListIncludesObsoleteButDoesNotPullStudiesOrUncertainties()
    {
        var t = Text(await service.ExportAsync(principal,Request(MethodPdfKind.LIST))); Assert.Contains("registros: 2",t); Assert.Contains("OTRO-METODO-PRIVADO-QA",t); Assert.Contains("OBSOLETE",t); Assert.DoesNotContain("ALCANCE-ESTUDIO-QA",t); Assert.DoesNotContain("CD4-SIMULACRO",t); Assert.DoesNotContain("PARAMETRO-QA",t);
    }
    [Fact] public async Task NullDatesEmptyStudiesAndEmptyListAreExplicit()
    {
        await Change(async db => { db.MethodValidations.RemoveRange(await db.MethodValidations.Where(c => c.MethodVersionId == otherVersion).ToListAsync()); db.MethodVersions.RemoveRange(await db.MethodVersions.Where(v => v.MethodId == other).ToListAsync()); db.MeasurementUncertainties.RemoveRange(await db.MeasurementUncertainties.Where(u => u.MethodId == other).ToListAsync()); });
        var t = Text(await service.ExportAsync(principal,new(MethodPdfKind.DOSSIER,other))); Assert.Contains("No consta (fecha sin informar)",t); Assert.Contains("No constan versiones registradas",t); Assert.Contains("No constan incertidumbres registradas",t); Assert.DoesNotContain("01/01/0001",t);
        await Change(async db => { db.MethodAuthorizations.RemoveRange(await db.MethodAuthorizations.ToListAsync()); db.Methods.RemoveRange(await db.Methods.ToListAsync()); }); Assert.Contains("No constan métodos guardados",Text(await service.ExportAsync(principal,Request(MethodPdfKind.LIST))));
    }
    [Fact] public async Task MissingDocumentMetadataDoesNotInventDeletionOrSubstituteEvidence()
    {
        await AllowDocuments(); await Change(async db => (await db.MeasurementUncertainties.SingleAsync(u => u.Id == uncertainty)).EvidenceDocumentId = Guid.NewGuid()); var t = Text(await service.ExportAsync(principal,Request(MethodPdfKind.UNCERTAINTY))); Assert.Contains("No localizado en el catálogo",t); Assert.DoesNotContain("TITULO-INCERTIDUMBRE-QA",t);
    }
    [Fact] public async Task MoreThanFiveHundredMethodsAndParametersAreNotTruncated()
    {
        await Change(db => { for (var i = 0; i < 502; i++) { db.Methods.Add(new() { Id = Guid.NewGuid(), Code = "MET-FILA-QA-"+i, Name = "Simulacro" }); db.MethodValidations.Add(new() { Id = Guid.NewGuid(), MethodVersionId = version, Parameter = "PARAM-FILA-QA-"+i, Result = "Resultado" }); } return Task.CompletedTask; });
        Assert.Contains("registros: 504",Text(await service.ExportAsync(principal,Request(MethodPdfKind.LIST)))); Assert.Contains("PARAM-FILA-QA-501",Text(await service.ExportAsync(principal,Request(MethodPdfKind.VERSION))));
    }
    [Fact] public async Task LongUnicodeAndLaterEditsPreserveCapturedEvidence()
    {
        await Change(async db => (await db.MethodValidations.SingleAsync(c => c.Id == check)).Notes = string.Join("\n",Enumerable.Repeat("Validación de citometría, precisión y revisión clínica del simulacro.",70))+"\nFIN-TEXTO-QA");
        renderer.Before = () => Change(async db => (await db.MethodValidations.SingleAsync(c => c.Id == check)).Result = "RESULTADO-POSTERIOR-QA").GetAwaiter().GetResult(); var r = await service.ExportAsync(principal,Request(MethodPdfKind.VALIDATION)); var t = Text(r); Assert.Contains("FIN-TEXTO-QA",t); Assert.Contains("RESULTADO-GUARDADO-QA",t); Assert.DoesNotContain("RESULTADO-POSTERIOR-QA",t); using var stream = new MemoryStream(r.Bytes); using var pdf = PdfReader.Open(stream,PdfDocumentOpenMode.Import); Assert.True(pdf.PageCount > 2);
    }
    private MethodPdfRequest Request(MethodPdfKind kind) => kind switch { MethodPdfKind.LIST => new(kind),MethodPdfKind.DOSSIER => new(kind,method),MethodPdfKind.VERSION => new(kind,method,version),MethodPdfKind.VALIDATION => new(kind,method,version,check),_ => new(kind,method,RecordId:uncertainty) };
    private async Task AllowDocuments(bool print = true) => await Change(db => { db.RolePermissions.Add(new() { RoleId = role, Section = "Documents", CanRead = true, CanPrint = print }); return Task.CompletedTask; });
    private static ClaimsPrincipal Principal(Guid id) => new(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier,id.ToString()),new Claim(ClaimTypes.Name,"QA") },"QA"));
    private static string Text(MethodPdfResult r) => string.Join("\n",r.Report.Sections.SelectMany(s => s.Fields).Select(f => f.Label+"\n"+f.Value));
    private QmsDbContext Db() => new(options,keys);
    private int Count() { using var db = Db(); return db.AuditLogs.Count(); }
    private async Task Change(Func<QmsDbContext,Task> f) { await using var db = Db(); await f(db); await db.SaveChangesAsync(); }
    private string BusinessHash()
    {
        using var cmd = connection.CreateCommand(); cmd.CommandText = "SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%' AND name NOT IN ('AuditLogs','AuditChainLinks') ORDER BY name"; var names = new List<string>(); using(var r = cmd.ExecuteReader()) while(r.Read()) names.Add(r.GetString(0)); var b = new StringBuilder();
        foreach(var n in names) { cmd.CommandText = "SELECT * FROM \""+n.Replace("\"","\"\"")+"\""; var rows = new List<string>(); using var r = cmd.ExecuteReader(); while(r.Read()) { var v = new object[r.FieldCount]; r.GetValues(v); rows.Add(JsonSerializer.Serialize(v)); } b.Append(n).AppendJoin("\n",rows.OrderBy(x => x,StringComparer.Ordinal)); } return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(b.ToString())));
    }
    private sealed class Keys : IAuditIntegrityKeyProvider { public bool Fail; public byte[] PrimaryKey => Fail ? throw new InvalidOperationException("QA audit failure") : Enumerable.Repeat((byte)78,32).ToArray(); public IReadOnlyList<byte[]> VerificationKeys => new[] { PrimaryKey }; }
    private sealed class Factory(DbContextOptions<QmsDbContext> options,Keys keys) : IDbContextFactory<QmsDbContext> { public QmsDbContext CreateDbContext() => new(options,keys); }
    private sealed class Renderer : IMethodPdfRenderer { public Action? Before; public int Calls; public byte[] Render(ControlledRecordReport report) { Calls++; Before?.Invoke(); return new ControlledRecordPdfService().Create(report); } }
    public void Dispose() { users.Dispose(); identity.Dispose(); connection.Dispose(); }
}
