using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using PdfSharp.Pdf.IO;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Web.Services;

namespace QMSFlowDoc.Tests.Compliance;

public sealed partial class EquipmentPdfExportTests
{
    public static IEnumerable<object[]> RecordKinds=>Enum.GetValues<EquipmentRecordKind>().Select(k=>new object[]{k});
    private async Task<EquipmentPdfRequest> IndividualRequestAsync(EquipmentRecordKind kind)
    {
        var options=await service.ListRecordsAsync(principal,equipment,kind);
        Assert.NotEmpty(options);
        return new(equipment,RecordKind:kind,RecordId:options[0].Id);
    }
    [Theory][MemberData(nameof(RecordKinds))]
    public async Task IndividualSelectorAndPdfRequireReadAndPrint(EquipmentRecordKind kind)
    {
        var request=await IndividualRequestAsync(kind);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ListRecordsAsync(readPrincipal,equipment,kind));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ExportAsync(readPrincipal,request));
        await ChangeAsync(async db=>(await db.RolePermissions.SingleAsync(p=>p.RoleId==role)).CanRead=false);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ListRecordsAsync(principal,equipment,kind));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ExportAsync(principal,request));
        Assert.Equal(0,renderer.Calls);
    }
    [Theory][MemberData(nameof(RecordKinds))]
    public async Task IndividualRecordMustMatchEquipmentAndType(EquipmentRecordKind kind)
    {
        var request=await IndividualRequestAsync(kind);
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ExportAsync(principal,request with{EquipmentId=other}));
        var wrong=kind==EquipmentRecordKind.ACCEPTANCE?EquipmentRecordKind.MAINTENANCE:EquipmentRecordKind.ACCEPTANCE;
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ExportAsync(principal,request with{RecordKind=wrong}));
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ExportAsync(principal,request with{RecordId=Guid.NewGuid()}));
        Assert.Equal(0,renderer.Calls);await using var db=Db();Assert.Empty(await db.AuditLogs.ToListAsync());
    }
    [Theory][MemberData(nameof(RecordKinds))]
    public async Task IndividualPdfRendersExactlyOneReadOnlyAuditedRecord(EquipmentRecordKind kind)
    {
        var request=await IndividualRequestAsync(kind);var before=BusinessHash();
        var result=await service.ExportAsync(principal,request);Assert.Equal(before,BusinessHash());
        var text=Text(result);Assert.Single(result.Report.Sections);Assert.Equal(4,result.Report.Sections[0].Fields.Count);
        Assert.Contains("Un único registro de tipo "+kind,text);Assert.Contains(request.RecordId.ToString()!,text);
        Assert.DoesNotContain("LICENSE-SECRET-DO-NOT-EXPORT",text);Assert.DoesNotContain("GLOBAL-NOT-EQUIPMENT-QA",text);
        if(kind!=EquipmentRecordKind.REPAIR)Assert.DoesNotContain("NOTA-REPARACION-QA",text);
        if(kind!=EquipmentRecordKind.QC)Assert.DoesNotContain("VALORES-QC-QA",text);
        if(kind!=EquipmentRecordKind.CALIBRATION)Assert.DoesNotContain("INCERTIDUMBRE-QA",text);
        await using var db=Db();var a=await db.AuditLogs.SingleAsync();
        Assert.Equal(request.RecordId,a.EntityId);Assert.NotEqual(nameof(Equipment),a.EntityType);Assert.Equal(actor,a.UserId);
        Assert.Contains("REGISTRO "+kind,a.Reason);Assert.Contains(equipment.ToString(),a.Reason);
        Assert.Contains(result.SnapshotHash,a.Reason);Assert.Contains(Convert.ToHexString(SHA256.HashData(result.Bytes)),a.Reason);
        Assert.Single(await db.AuditChainLinks.ToListAsync());
        using var stream=new MemoryStream(result.Bytes);using var pdf=PdfReader.Open(stream,PdfDocumentOpenMode.Import);Assert.True(pdf.PageCount>0);
        if(Environment.GetEnvironmentVariable("QMS_EQUIPMENT_RECORD_PDF_QA_DIR") is {} dir)
        {Directory.CreateDirectory(dir);await File.WriteAllBytesAsync(Path.Combine(dir,"equipamiento-registro-"+kind.ToString().ToLowerInvariant()+".pdf"),result.Bytes);}
    }
    [Theory][MemberData(nameof(RecordKinds))]
    public async Task IndividualPdfRevocationDuringRenderingPreventsDelivery(EquipmentRecordKind kind)
    {
        var request=await IndividualRequestAsync(kind);
        renderer.Before=()=>ChangeAsync(async db=>(await db.RolePermissions.SingleAsync(p=>p.RoleId==role)).CanPrint=false).GetAwaiter().GetResult();
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ExportAsync(principal,request));
        await using var db=Db();Assert.Empty(await db.AuditLogs.ToListAsync());
    }
    [Theory][MemberData(nameof(RecordKinds))]
    public async Task IndividualPdfAuditFailureDoesNotReturnFileOrChangeSource(EquipmentRecordKind kind)
    {
        var request=await IndividualRequestAsync(kind);var before=BusinessHash();keys.Fail=true;
        await Assert.ThrowsAnyAsync<Exception>(()=>service.ExportAsync(principal,request));keys.Fail=false;Assert.Equal(before,BusinessHash());
        await using var db=Db();Assert.Empty(await db.AuditLogs.ToListAsync());
    }
    [Fact]public async Task InvalidIndividualRequestsDoNotFallBackToDossier()
    {
        var invalid=new[]{new EquipmentPdfRequest(RecordKind:EquipmentRecordKind.QC,RecordId:Guid.NewGuid()),
            new(equipment,RecordKind:EquipmentRecordKind.QC),new(equipment,RecordId:Guid.NewGuid()),
            new(equipment,RecordKind:(EquipmentRecordKind)99,RecordId:Guid.NewGuid()),new(equipment,RecordKind:EquipmentRecordKind.QC,RecordId:Guid.Empty),
            new(equipment,Search:"ignored",RecordKind:EquipmentRecordKind.QC,RecordId:Guid.NewGuid())};
        foreach(var r in invalid)await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ExportAsync(principal,r));
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ListRecordsAsync(principal,Guid.Empty,EquipmentRecordKind.QC));
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ListRecordsAsync(principal,equipment,(EquipmentRecordKind)99));
        Assert.Equal(0,renderer.Calls);
    }
    [Fact]public async Task SelectorIncludesVoidedQcInactivePlansAndNoRowsFromOtherEquipment()
    {
        var before=BusinessHash();
        var qc=await service.ListRecordsAsync(principal,equipment,EquipmentRecordKind.QC);
        Assert.Single(qc);Assert.Contains("ANULADO",qc[0].Label);Assert.Contains("Fecha no consta",qc[0].Label);
        var plan=await service.ListRecordsAsync(principal,equipment,EquipmentRecordKind.MAINTENANCE_PLAN);
        Assert.Single(plan);Assert.Contains("INACTIVO",plan[0].Label);
        Assert.Empty(await service.ListRecordsAsync(principal,other,EquipmentRecordKind.QC));
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ListRecordsAsync(principal,Guid.NewGuid(),EquipmentRecordKind.QC));
        Assert.Equal(before,BusinessHash());await using var db=Db();Assert.Empty(await db.AuditLogs.ToListAsync());
    }
    [Fact]public async Task SelectorAndPdfSupportHistoricalEquipmentWithoutRestoringIt()
    {
        await ChangeAsync(async db=>(await db.Equipments.SingleAsync(e=>e.Id==equipment)).IsDeleted=true);
        var request=await IndividualRequestAsync(EquipmentRecordKind.QC);var before=BusinessHash();
        var result=await service.ExportAsync(principal,request);Assert.Equal(before,BusinessHash());
        Assert.Contains("Equipo en papelera: Sí",Text(result));Assert.Contains("Registro anulado (histórico): Sí",Text(result));
    }
    [Fact]public async Task SelectorSortsActualDatesAcrossMonthBoundariesAndHasNoFiveRowLimit()
    {
        await ChangeAsync(db=>
        {
            for(var i=0;i<9;i++)db.MaintenanceEvents.Add(new(){Id=Guid.NewGuid(),EquipmentId=equipment,PlanName="Orden QA "+i,PerformedAt=new DateTime(2026,9,29).AddDays(i)});
            return Task.CompletedTask;
        });
        var options=await service.ListRecordsAsync(principal,equipment,EquipmentRecordKind.MAINTENANCE);
        Assert.Equal(10,options.Count);Assert.Contains("07/10/2026",options[0].Label);Assert.Contains("Fecha no consta",options[^1].Label);
        var result=await service.ExportAsync(principal,new(equipment,RecordKind:EquipmentRecordKind.MAINTENANCE,RecordId:options[8].Id));
        Assert.Contains("Orden QA 0",Text(result));Assert.DoesNotContain("Orden QA 8",Text(result));
    }
    [Fact]public async Task SelectorCannotBeReusedAfterAccountOrPermissionsChange()
    {
        var request=await IndividualRequestAsync(EquipmentRecordKind.CALIBRATION);
        await ChangeAsync(async db=>{var u=await db.Users.SingleAsync(u=>u.Id==actor);u.LockoutEnabled=true;u.LockoutEnd=DateTimeOffset.UtcNow.AddHours(1);});
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ListRecordsAsync(principal,equipment,EquipmentRecordKind.CALIBRATION));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ExportAsync(principal,request));
        await ChangeAsync(async db=>{var u=await db.Users.SingleAsync(u=>u.Id==actor);u.LockoutEnd=null;u.IsActive=false;});
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ListRecordsAsync(principal,equipment,EquipmentRecordKind.CALIBRATION));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ExportAsync(principal,request));
    }
    [Fact]public async Task SelectorAbbreviatesUnicodeLabelsButNeverThePdfSource()
    {
        var longText=string.Concat(Enumerable.Repeat("🔬",130))+"FIN-REGISTRO-QA";
        await ChangeAsync(async db=>(await db.EquipmentIncidents.SingleAsync()).Description=longText);
        var index=await service.ListRecordsAsync(principal,equipment,EquipmentRecordKind.INCIDENT);
        // IncidentType is preferred for the label; use a history description as a long index label instead.
        await ChangeAsync(async db=>{var h=await db.EquipmentHistory.SingleAsync();h.ActionType="";h.Description=longText;});
        index=await service.ListRecordsAsync(principal,equipment,EquipmentRecordKind.HISTORY);
        Assert.DoesNotContain("�",index[0].Label);Assert.Contains("…",index[0].Label);Assert.DoesNotContain("FIN-REGISTRO-QA",index[0].Label);
        var r=await service.ExportAsync(principal,new(equipment,RecordKind:EquipmentRecordKind.HISTORY,RecordId:index[0].Id));
        Assert.Contains("FIN-REGISTRO-QA",Text(r));
    }
    [Fact]public async Task RemovedSourceAfterSelectionDoesNotBecomeAnotherRecordOrDossier()
    {
        var request=await IndividualRequestAsync(EquipmentRecordKind.HISTORY);
        await ChangeAsync(async db=>db.EquipmentHistory.Remove(await db.EquipmentHistory.SingleAsync()));
        await Assert.ThrowsAsync<DocumentWorkflowException>(()=>service.ExportAsync(principal,request));
        Assert.Equal(0,renderer.Calls);await using var db=Db();Assert.Empty(await db.AuditLogs.ToListAsync());
    }
    [Fact]public async Task SelectorUsesAvailablePlanDatesWhenNextDateIsMissing()
    {
        await ChangeAsync(async db=>
        {
            var m=await db.MaintenancePlans.SingleAsync();m.StartDate=new DateTime(2026,10,1);m.NextDueDate=null;
            var c=await db.EquipmentCalibrationPlans.SingleAsync();c.LastCalibrationDate=new DateTime(2026,9,15);c.NextCalibrationDate=null;
        });
        var plans=await service.ListRecordsAsync(principal,equipment,EquipmentRecordKind.MAINTENANCE_PLAN);Assert.Contains("01/10/2026",plans[0].Label);
        plans=await service.ListRecordsAsync(principal,equipment,EquipmentRecordKind.CALIBRATION_PLAN);Assert.Contains("15/09/2026",plans[0].Label);
    }
}
