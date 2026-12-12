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

public sealed class InventoryPdfExportTests:IDisposable
{
    private readonly SqliteConnection connection=new("Data Source=:memory:");
    private readonly DbContextOptions<QmsDbContext> options;
    private readonly QmsDbContext identity;
    private readonly UserManager<ApplicationUser> users;
    private readonly Keys keys=new();
    private readonly Renderer renderer=new();
    private readonly Guid actor=Guid.NewGuid(),reader=Guid.NewGuid(),role=Guid.NewGuid(),reagent=Guid.NewGuid(),lot=Guid.NewGuid(),deleted=Guid.NewGuid();
    private readonly ClaimsPrincipal principal,readPrincipal;
    private readonly InventoryPdfExportService service;
    private readonly DateOnly day=new(2026,7,6);
    public static IEnumerable<object[]> Kinds=>Enum.GetValues<InventoryPdfKind>().Select(k=>new object[]{k});
    public InventoryPdfExportTests()
    {
        connection.Open();options=new DbContextOptionsBuilder<QmsDbContext>().UseSqlite(connection).Options;
        identity=new(options,keys);identity.Database.EnsureCreated();
        users=new(new UserStore<ApplicationUser,ApplicationRole,QmsDbContext,Guid>(identity),Options.Create(new IdentityOptions()),new PasswordHasher<ApplicationUser>(),[],[],new UpperInvariantLookupNormalizer(),new IdentityErrorDescriber(),null!,NullLogger<UserManager<ApplicationUser>>.Instance);
        foreach(var id in new[]{actor,reader})Assert.True(users.CreateAsync(new(){Id=id,UserName="qa-"+id,FullName=id==actor?"Autor inventario SIMULACRO":"Lector SIMULACRO",IsActive=true},"Only-QA-Credential841!").GetAwaiter().GetResult().Succeeded);
        var rr=Guid.NewGuid();identity.Roles.AddRange(new(){Id=role,Name="Calidad QA",NormalizedName="CALIDAD QA"},new(){Id=rr,Name="Lector QA",NormalizedName="LECTOR QA"});
        identity.UserRoles.AddRange(new(){UserId=actor,RoleId=role},new(){UserId=reader,RoleId=rr});
        identity.RolePermissions.AddRange(new(){RoleId=role,Section="Inventory",CanRead=true,CanPrint=true},new(){RoleId=rr,Section="Inventory",CanRead=true,CanPrint=false});
        var supplier=new Supplier{Id=Guid.NewGuid(),Name="Proveedor archivado QA",IsDeleted=true};identity.Suppliers.Add(supplier);
        var loc=new StorageLocation{Id=Guid.NewGuid(),Name="Nevera QA"};identity.StorageLocations.Add(loc);
        identity.Reagents.AddRange(new(){Id=reagent,Name="CD19 SIMULACRO",InternalCode="R-QA",Manufacturer="Fabricante QA",Reference="REF-QA",ManufacturerCode="FAB-19",Fluorescence="APC",ReagentType="Anticuerpo",SupplierId=supplier.Id,MinStock=20,TargetStock=40,ReorderQty=20,DefaultLocationId=loc.Id,StorageConditions="2 a 8 °C",OpenShelfLifeDays=null},new(){Id=Guid.NewGuid(),Name="CD3 bloqueado QA",InternalCode="R-BLOCK",Status=ReagentStatus.BLOQUEADO},new(){Id=deleted,Name="Reactivo en papelera QA",InternalCode="R-PAPELERA",IsDeleted=true});
        identity.ReagentLots.AddRange(new(){Id=lot,ReagentId=reagent,LotNumber="LOTE-QA",AvailableQty=10,ReceivedQty=12,ExpiryDate=DateTime.Today.AddDays(-1),ReceivedDate=day.ToDateTime(TimeOnly.MinValue),Status=LotStatus.RELEASED,LocationId=loc.Id},new(){Id=Guid.NewGuid(),ReagentId=reagent,LotNumber="BLOQUEADO-QA",AvailableQty=5,ReceivedQty=5,ExpiryDate=DateTime.Today.AddMonths(2),Status=LotStatus.BLOCKED},new(){Id=Guid.NewGuid(),ReagentId=reagent,LotNumber="CONSUMIDO-QA",AvailableQty=2,Status=LotStatus.CONSUMED});
        identity.InventoryMovements.AddRange(Move(InventoryMovementType.IN,12),Move(InventoryMovementType.OUT,-2),Move(InventoryMovementType.WASTE,-1),Move(InventoryMovementType.ADJUST,0),new(){Id=Guid.NewGuid(),ReagentId=deleted,MovedAt=Start(day).AddHours(8),MovementType=InventoryMovementType.RETURN,Qty=3,Reason="Historia de papelera QA",UserId=actor});
        identity.SystemSettings.Add(new(){Key="Laboratory.OrganizationName",Value="LABORATORIO QA - SIMULACRO"});identity.SaveChanges();
        principal=Principal(actor);readPrincipal=Principal(reader);
        var factory=new Factory(options,keys);service=new(factory,new(factory,new PermissionService(identity,null!,users)),renderer,keys);
    }
    private InventoryMovement Move(InventoryMovementType type,decimal qty)=>new(){Id=Guid.NewGuid(),ReagentId=reagent,ReagentLotId=lot,MovementType=type,Qty=qty,MovedAt=Start(day).AddHours(10),UserId=actor,Reason="Motivo QA "+type,Notes="Nota íntegra QA",ReferenceType="Control QA",ReferenceId=Guid.NewGuid()};
    private InventoryPdfRequest Request(InventoryPdfKind k)=>k switch
    {
        InventoryPdfKind.IN or InventoryPdfKind.OUT=>new(k,From:day,To:day),
        InventoryPdfKind.ACTIVE_AT_DATE=>new(k,AtDate:day),
        InventoryPdfKind.REAGENT=>new(k,reagent),_=>new(k)
    };
    [Theory][MemberData(nameof(Kinds))]
    public async Task EveryPdfRequiresReadAndPrint(InventoryPdfKind kind)
    {
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ExportAsync(readPrincipal,Request(kind)));
        await ChangeAsync(async db=>(await db.RolePermissions.SingleAsync(p=>p.RoleId==role)).CanRead=false);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ExportAsync(principal,Request(kind)));Assert.Equal(0,renderer.Calls);
    }
    [Theory][MemberData(nameof(Kinds))]
    public async Task EveryPdfRechecksRevokedPermissionsAfterRendering(InventoryPdfKind kind)
    {
        renderer.Before=()=>ChangeAsync(async db=>(await db.RolePermissions.SingleAsync(p=>p.RoleId==role)).CanPrint=false).GetAwaiter().GetResult();
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ExportAsync(principal,Request(kind)));
        await using var db=Db();Assert.Empty(await db.AuditLogs.ToListAsync());
    }
    [Theory][MemberData(nameof(Kinds))]
    public async Task EveryPdfBlocksInactiveOrLockedAccounts(InventoryPdfKind kind)
    {
        await ChangeAsync(async db=>(await db.Users.SingleAsync(u=>u.Id==actor)).IsActive=false);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ExportAsync(principal,Request(kind)));
        await ChangeAsync(async db=>{var u=await db.Users.SingleAsync(u=>u.Id==actor);u.IsActive=true;u.LockoutEnabled=true;u.LockoutEnd=DateTimeOffset.UtcNow.AddHours(1);});
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ExportAsync(principal,Request(kind)));
    }
    [Theory][MemberData(nameof(Kinds))]
    public async Task EveryPdfPreservesSourceAndAuditsExactHashes(InventoryPdfKind kind)
    {
        var before=BusinessHash();var r=await service.ExportAsync(principal,Request(kind));Assert.Equal(before,BusinessHash());
        await using var db=Db();var audit=await db.AuditLogs.SingleAsync();Assert.Equal("EXPORT_INVENTORY_PDF",audit.Action);Assert.Equal(actor,audit.UserId);
        Assert.Contains(r.SnapshotHash,audit.Reason);Assert.Contains(Convert.ToHexString(SHA256.HashData(r.Bytes)),audit.Reason);Assert.Contains(kind.ToString(),audit.Reason);Assert.Single(await db.AuditChainLinks.ToListAsync());
        using var stream=new MemoryStream(r.Bytes);using var pdf=PdfReader.Open(stream,PdfDocumentOpenMode.Import);Assert.True(pdf.PageCount>0);
        if(Environment.GetEnvironmentVariable("QMS_INVENTORY_PDF_QA_DIR") is {} dir){Directory.CreateDirectory(dir);await File.WriteAllBytesAsync(Path.Combine(dir,"inventario-"+kind.ToString().ToLowerInvariant()+".pdf"),r.Bytes);}
    }
    [Theory][MemberData(nameof(Kinds))]
    public async Task AuditFailureBlocksDeliveryAndDoesNotMutateSource(InventoryPdfKind kind)
    {
        var before=BusinessHash();keys.Fail=true;await Assert.ThrowsAnyAsync<Exception>(()=>service.ExportAsync(principal,Request(kind)));keys.Fail=false;Assert.Equal(before,BusinessHash());
        await using var db=Db();Assert.Empty(await db.AuditLogs.ToListAsync());
    }
    [Fact]public async Task InvalidRequestsDoNotIgnoreForeignFiltersOrDates()
    {
        var invalid=new[]{new InventoryPdfRequest((InventoryPdfKind)99),new(InventoryPdfKind.IN),new(InventoryPdfKind.IN,From:day.AddDays(1),To:day),new(InventoryPdfKind.IN,From:day,To:DateOnly.MaxValue),new(InventoryPdfKind.ACTIVE_AT_DATE),new(InventoryPdfKind.ACTIVE_AT_DATE,AtDate:DateOnly.MaxValue),new(InventoryPdfKind.CATALOG,reagent),new(InventoryPdfKind.CATALOG,From:day),new(InventoryPdfKind.REAGENT),new(InventoryPdfKind.ORDER,Search:"ignored"),new(InventoryPdfKind.MOVEMENTS,StockFilter:"low"),new(InventoryPdfKind.CATALOG,StockFilter:"bad"),new(InventoryPdfKind.CATALOG,Search:new string('a',501))};
        foreach(var r in invalid)await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ExportAsync(principal,r));Assert.Equal(0,renderer.Calls);
    }
    [Fact]public async Task CatalogFiltersMatchStockRulesWithoutCallingBlockedStockUsable()
    {
        var r=await service.ExportAsync(principal,new(InventoryPdfKind.CATALOG,Search:"cd19",StockFilter:"low"));var t=Text(r);
        Assert.Contains("Saldo mostrado 15",t);Assert.Contains("BLOQUEADO-QA",t);Assert.DoesNotContain("Lote con saldo · CONSUMIDO-QA",t);Assert.DoesNotContain("R-PAPELERA",t);
        Assert.Contains("NO es stock utilizable",t);Assert.Contains("Proveedor archivado QA",t);Assert.Contains("Caducidad de fabricante transcurrida",t);Assert.Contains("Vida útil abierta configurada No consta",t);
        r=await service.ExportAsync(principal,new(InventoryPdfKind.CATALOG,Search:"does-not-exist"));Assert.Contains("No hay reactivos",Text(r));
    }
    [Fact]public async Task ReagentDossierIncludesAllLotsAndDoesNotInferReleaseApproval()
    {
        var t=Text(await service.ExportAsync(principal,Request(InventoryPdfKind.REAGENT)));
        Assert.Contains("CONSUMIDO-QA",t);Assert.Contains("saldo ACTUAL 2",t);Assert.Contains("liberación incompleta",t);Assert.Contains("No consta identidad",t);Assert.Contains("Autor inventario SIMULACRO",t);Assert.Contains("cantidad firmada -2",t);Assert.DoesNotContain("01/01/0001",t);
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ExportAsync(principal,new(InventoryPdfKind.REAGENT,Guid.NewGuid())));
    }
    [Fact]public async Task DeletedReagentHistoryIsPreservedAndPrintableButExcludedFromCatalog()
    {
        var t=Text(await service.ExportAsync(principal,new(InventoryPdfKind.MOVEMENTS)));Assert.Contains("Historia de papelera QA",t);Assert.Contains("papelera Sí",t);
        t=Text(await service.ExportAsync(principal,new(InventoryPdfKind.REAGENT,deleted)));Assert.Contains("R-PAPELERA",t);Assert.Contains("papelera Sí",t);
    }
    [Fact]public async Task MovementsExportIsNotLimitedTo500Rows()
    {
        await ChangeAsync(db=>{for(var i=0;i<505;i++){var m=Move(InventoryMovementType.IN,1);m.Reason="QA-FILA-"+i.ToString("D3");db.InventoryMovements.Add(m);}return Task.CompletedTask;});
        var t=Text(await service.ExportAsync(principal,new(InventoryPdfKind.MOVEMENTS)));Assert.Contains("Movimientos: 510",t);Assert.Contains("QA-FILA-504",t);
    }
    [Fact]public async Task InclusiveLocalDaysUseExclusiveNextMidnightNotWholeSecondTruncation()
    {
        await ChangeAsync(db=>{var last=Move(InventoryMovementType.IN,1);last.MovedAt=Start(day.AddDays(1)).AddTicks(-1);last.Reason="ULTIMO-TICK-QA";db.InventoryMovements.Add(last);var next=Move(InventoryMovementType.IN,1);next.MovedAt=Start(day.AddDays(1));next.Reason="DIA-SIGUIENTE-QA";db.InventoryMovements.Add(next);return Task.CompletedTask;});
        var t=Text(await service.ExportAsync(principal,Request(InventoryPdfKind.IN)));Assert.Contains("ULTIMO-TICK-QA",t);Assert.DoesNotContain("DIA-SIGUIENTE-QA",t);
    }
    [Fact]public async Task OutIncludesWasteButDoesNotRewriteSignsOrIncludeAdjustments()
    {
        var t=Text(await service.ExportAsync(principal,Request(InventoryPdfKind.OUT)));Assert.Contains("Motivo QA OUT",t);Assert.Contains("Motivo QA WASTE",t);Assert.Contains("cantidad firmada -2",t);Assert.DoesNotContain("Motivo QA ADJUST",t);Assert.DoesNotContain("Motivo QA IN",t);
    }
    [Fact]public async Task OrderIsOnlyANonBindingProposalWithExistingThresholdFormula()
    {
        var t=Text(await service.ExportAsync(principal,Request(InventoryPdfKind.ORDER)));Assert.Contains("Cantidad sugerida para valorar: 25",t);Assert.Contains("no pedido aprobado",t);Assert.DoesNotContain("CD3 bloqueado QA",t);
    }
    [Fact]public async Task DateQueryLabelsPreviousConsumptionAndDoesNotInventHistoricalStock()
    {
        var t=Text(await service.ExportAsync(principal,new(InventoryPdfKind.ACTIVE_AT_DATE,AtDate:day.AddDays(1),Search:"LOTE-QA")));
        Assert.Contains("Último OUT anterior",t);Assert.Contains("NO prueba de consumo ese día",t);Assert.Contains("saldo ACTUAL 10",t);Assert.Contains("No reconstruye cantidad histórica",t);Assert.DoesNotContain("HistoricalQty",t);
        t=Text(await service.ExportAsync(principal,new(InventoryPdfKind.ACTIVE_AT_DATE,AtDate:day.AddDays(-1))));Assert.Contains("No consta OUT anterior",t);
    }
    [Fact]public async Task DateQueryShowsMultipleLotsAndDoesNotLoseUnlinkedConsumption()
    {
        await ChangeAsync(db=>{var m=Move(InventoryMovementType.OUT,2);m.ReagentLotId=null;db.InventoryMovements.Add(m);var m2=Move(InventoryMovementType.OUT,-1);m2.ReagentLotId=identity.ReagentLots.AsNoTracking().Single(l=>l.LotNumber=="BLOQUEADO-QA").Id;db.InventoryMovements.Add(m2);return Task.CompletedTask;});
        var t=Text(await service.ExportAsync(principal,Request(InventoryPdfKind.ACTIVE_AT_DATE)));Assert.Contains("BLOQUEADO-QA",t);Assert.Contains("sin identificación o no pertenece",t);Assert.Contains("Referencias incluidas: 4",t);
    }
    [Fact]public async Task CsvGuardChecksCurrentRightsAndAuditsHashWithoutChangingLayout()
    {
        const string csv="Código;Nombre\r\nQA;texto";
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.LogLegacyCsvAsync(readPrincipal,"ALL",csv));
        var before=BusinessHash();await service.LogLegacyCsvAsync(principal,"ALL",csv);Assert.Equal(before,BusinessHash());
        await using var db=Db();var a=await db.AuditLogs.SingleAsync();Assert.Equal("EXPORT_INVENTORY_CSV",a.Action);Assert.Contains(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("\uFEFF"+csv))),a.Reason);
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.LogLegacyCsvAsync(principal,"bad",csv));
    }
    [Fact]public async Task SnapshotIsNotReplacedIfSourceChangesWhileRendering()
    {
        renderer.Before=()=>ChangeAsync(async db=>(await db.Reagents.SingleAsync(r=>r.Id==reagent)).Name="CAMBIO-POSTERIOR-QA").GetAwaiter().GetResult();
        var t=Text(await service.ExportAsync(principal,Request(InventoryPdfKind.CATALOG)));Assert.Contains("CD19 SIMULACRO",t);Assert.DoesNotContain("CAMBIO-POSTERIOR-QA",t);
    }
    [Fact]public async Task ForgedAdminClaimDoesNotReplaceCurrentPermissions()
    {
        var forged=new ClaimsPrincipal(new ClaimsIdentity(readPrincipal.Claims.Append(new Claim(ClaimTypes.Role,"Administrador")),"QA"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ExportAsync(forged,Request(InventoryPdfKind.CATALOG)));
    }
    [Theory][InlineData("=1+1")][InlineData(" +CMD")][InlineData("-1+2")][InlineData("@SUM(1)")][InlineData("\ttexto")][InlineData("\rtexto")]
    public void CsvTextDoesNotBecomeASpreadsheetFormula(string value)
    {
        var escaped=QMSFlowDoc.Web.Components.Pages.InventoryHelpers.EscCsv(value);
        Assert.StartsWith("'",escaped.TrimStart('"'));
    }
    [Fact]public void CsvInternalCodeUsesTheSameEscapingAsOtherText()
    {
        var csv=QMSFlowDoc.Web.Components.Pages.InventoryHelpers.BuildFullReagentListCsv(new(){new(){Name="QA",InternalCode="=QA;\"CODE\""}});
        Assert.Contains("\"'=QA;\"\"CODE\"\"\"",csv);
    }
    [Fact]public async Task MismatchedLotAndReagentAreVisibleRatherThanSilentlyRelabelled()
    {
        await ChangeAsync(db=>{var m=Move(InventoryMovementType.ADJUST,0);m.ReagentId=deleted;db.InventoryMovements.Add(m);return Task.CompletedTask;});
        var t=Text(await service.ExportAsync(principal,Request(InventoryPdfKind.REAGENT)));Assert.Contains("lote vinculado a otro reactivo",t);
    }

    [Fact]
    public async Task HistoricalPdfIdentifiesAllFiveLegacyActionsWithoutRewritingSource()
    {
        var scenarios = new[]
        {
            (InventoryMovementType.IN, 12m, "Lote LOTE-QA registrado en cuarentena - pendiente de liberación",
                "REGISTER_LOT", $"Lote registrado en cuarentena: LOTE-QA para reactivo {reagent}. Ubicación: sin asignar."),
            (InventoryMovementType.IN, 2.5m, "Lote LOTE-QA adicionado (Fusión con lote existente)",
                "REGISTER_LOT_ADDITION", "Adición de stock a lote existente: LOTE-QA (+2,5 uds.)"),
            (InventoryMovementType.ADJUST, 0m, "Liberación de cuarentena. Criterios: conforme",
                "RELEASE_LOT", "Lote LOTE-QA liberado de cuarentena. Criterios: conforme"),
            (InventoryMovementType.OUT, -1m, "Descuento rápido por consumo clínico",
                "ADJUST_STOCK", "Stock ajustado en -1 unidades (OUT). Motivo: Descuento rápido por consumo clínico"),
            (InventoryMovementType.ADJUST, 0m, "Estado de lote cambiado de RELEASED a IN_USE",
                "LOT_STATUS_CHANGE", "Estado de lote cambiado de RELEASED a IN_USE")
        };
        var expected = new Dictionary<Guid, Guid>();
        await ChangeAsync(db =>
        {
            foreach (var (type, qty, reason, action, details) in scenarios)
            {
                var movement = LegacyMove(type, qty, reason);
                var audit = HistoricalAudit(movement, action, details);
                expected.Add(movement.Id, audit.Id);
                db.InventoryMovements.Add(movement);
                db.AuditLogs.Add(audit);
            }
            var unresolved = LegacyMove(InventoryMovementType.OUT, -1, "Sin evidencia en auditoría");
            db.InventoryMovements.Add(unresolved);
            return Task.CompletedTask;
        });
        var before = BusinessHash();
        var report = await service.ExportAsync(principal, Request(InventoryPdfKind.MOVEMENTS));
        foreach (var (movement, audit) in expected)
        {
            var row = MovementText(report, movement);
            Assert.Contains("Autor según auditoría:", row);
            Assert.Contains("Lector SIMULACRO", row); // Audit actor is not the PDF issuer.
            Assert.Contains("Evento de auditoría " + audit, row);
        }
        Assert.Contains("Autor registrado No consta identidad.", Text(report));
        Assert.Equal(before, BusinessHash());
        if (Environment.GetEnvironmentVariable("QMS_INVENTORY_PDF_QA_DIR") is { } dir)
        {
            Directory.CreateDirectory(dir);
            await File.WriteAllBytesAsync(Path.Combine(dir, "inventario-autores-historicos.pdf"), report.Bytes);
        }
    }

    [Theory]
    [InlineData("two-events")]
    [InlineData("neighbor-outside-period")]
    [InlineData("wrong-quantity")]
    [InlineData("wrong-reason")]
    [InlineData("too-late")]
    [InlineData("wrong-lot")]
    [InlineData("no-actor")]
    [InlineData("tampered")]
    public async Task HistoricalPdfDoesNotGuessAuthorship(string scenario)
    {
        var move = LegacyMove(InventoryMovementType.OUT, -1, "Consumo QA");
        move.MovedAt = Start(day);
        var audit = HistoricalAudit(move, "ADJUST_STOCK", "Stock ajustado en -1 unidades (OUT). Motivo: Consumo QA.");
        await ChangeAsync(db =>
        {
            db.InventoryMovements.Add(move);
            switch (scenario)
            {
                case "two-events": db.AuditLogs.Add(HistoricalAudit(move, audit.Action, audit.Details)); break;
                case "neighbor-outside-period":
                    var neighbor = Move(move.MovementType, move.Qty);
                    neighbor.Reason = move.Reason;
                    neighbor.MovedAt = move.MovedAt.AddMilliseconds(-100);
                    db.InventoryMovements.Add(neighbor);
                    break;
                case "wrong-quantity": audit.Details = audit.Details.Replace("-1", "-2"); break;
                case "wrong-reason": audit.Details = audit.Details.Replace("Consumo QA", "Consumo distinto"); break;
                case "too-late": audit.Timestamp = move.MovedAt.AddSeconds(4); break;
                case "wrong-lot": audit.EntityId = Guid.NewGuid(); break;
                case "no-actor": audit.UserId = Guid.Empty; break;
                case "tampered":
                    db.AuditLogs.Add(new AuditLog { Action = "QA_TAIL", Timestamp = audit.Timestamp.AddSeconds(1), UserId = actor });
                    break;
            }
            db.AuditLogs.Add(audit);
            return Task.CompletedTask;
        });
        if (scenario == "tampered")
        {
            await using var db = Db();
            Assert.Equal(1, await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE AuditLogs SET UserId = {actor.ToString()} WHERE Id = {audit.Id.ToString()}"));
            Assert.False((await AuditChainIntegrityService.VerifyAsync(db, keys)).IsValid);
        }
        var report = await service.ExportAsync(principal, Request(InventoryPdfKind.OUT));
        var row = MovementText(report, move.Id);
        Assert.Contains("Autor registrado No consta identidad.", row);
        Assert.DoesNotContain("Autor según auditoría", row);
    }

    [Fact]
    public async Task RecordedAuthorTakesPrecedenceOverHistoricalAudit()
    {
        var movement = Move(InventoryMovementType.OUT, -1);
        var audit = HistoricalAudit(movement, "ADJUST_STOCK", $"Stock ajustado en -1 unidades (OUT). Motivo: {movement.Reason}.");
        await ChangeAsync(db =>
        {
            db.InventoryMovements.Add(movement);
            db.AuditLogs.Add(audit);
            return Task.CompletedTask;
        });
        var row = MovementText(await service.ExportAsync(principal, Request(InventoryPdfKind.OUT)), movement.Id);
        Assert.Contains("Autor registrado", row);
        Assert.Contains("Autor inventario SIMULACRO", row);
        Assert.DoesNotContain("Lector SIMULACRO", row);
    }

    private InventoryMovement LegacyMove(InventoryMovementType type, decimal qty, string reason)
    {
        var movement = Move(type, qty);
        movement.UserId = null;
        movement.Reason = reason;
        return movement;
    }

    private AuditLog HistoricalAudit(InventoryMovement movement, string action, string details) => new()
    {
        EntityType = nameof(ReagentLot), EntityId = movement.ReagentLotId, Action = action,
        Details = details, Timestamp = movement.MovedAt.AddMilliseconds(120), UserId = reader, Result = "Success",
        AfterSnapshot = JsonSerializer.Serialize(new { Id = movement.ReagentLotId, movement.ReagentId })
    };

    private static string MovementText(InventoryPdfResult report, Guid movement) =>
        Assert.Single(report.Report.Sections.SelectMany(s => s.Fields), f => f.Label == "Movimiento · " + movement).Value ?? "";

    private static DateTime Start(DateOnly day)=>TimeZoneInfo.ConvertTimeToUtc(day.ToDateTime(TimeOnly.MinValue,DateTimeKind.Unspecified),TimeZoneInfo.Local);
    private static ClaimsPrincipal Principal(Guid id)=>new(new ClaimsIdentity(new[]{new Claim(ClaimTypes.NameIdentifier,id.ToString()),new Claim(ClaimTypes.Name,"QA")},"QA"));
    private static string Text(InventoryPdfResult r)=>string.Join("\n",r.Report.Sections.SelectMany(s=>s.Fields).Select(f=>f.Label+"\n"+f.Value));
    private QmsDbContext Db()=>new(options,keys);
    private async Task ChangeAsync(Func<QmsDbContext,Task> f){await using var db=Db();await f(db);await db.SaveChangesAsync();}
    private string BusinessHash()
    {
        using var cmd=connection.CreateCommand();cmd.CommandText="SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%' AND name NOT IN ('AuditLogs','AuditChainLinks') ORDER BY name";
        var names=new List<string>();using(var r=cmd.ExecuteReader())while(r.Read())names.Add(r.GetString(0));var text=new StringBuilder();
        foreach(var name in names){cmd.CommandText="SELECT * FROM \""+name.Replace("\"","\"\"")+"\"";var rows=new List<string>();using var r=cmd.ExecuteReader();while(r.Read()){var values=new object[r.FieldCount];r.GetValues(values);rows.Add(JsonSerializer.Serialize(values));}text.Append(name).AppendJoin("\n",rows.OrderBy(x=>x,StringComparer.Ordinal));}
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
    }
    private sealed class Keys:IAuditIntegrityKeyProvider{public bool Fail;public byte[] PrimaryKey=>Fail?throw new InvalidOperationException("QA audit failure"):Enumerable.Repeat((byte)68,32).ToArray();public IReadOnlyList<byte[]> VerificationKeys=>new[]{PrimaryKey};}
    private sealed class Factory(DbContextOptions<QmsDbContext> options,Keys keys):IDbContextFactory<QmsDbContext>{public QmsDbContext CreateDbContext()=>new(options,keys);}
    private sealed class Renderer:IInventoryPdfRenderer{public int Calls;public Action? Before;public byte[] Render(ControlledRecordReport r){Calls++;Before?.Invoke();return new ControlledRecordPdfService().Create(r);}}
    public void Dispose(){users.Dispose();identity.Dispose();connection.Dispose();}
}
