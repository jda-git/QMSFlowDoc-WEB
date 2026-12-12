using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Infrastructure.Services.Documents;

namespace QMSFlowDoc.Web.Services;

public sealed partial class CocktailService
{
    public Task<byte[]> ExportBatchAsync(ClaimsPrincipal principal, Guid id, bool label) =>
        RenderBatchAsync(principal, id, label ? "PRINT_COCKTAIL_LABEL" : "EXPORT_COCKTAIL_BATCH_PDF",
            (pdf, batch, laboratory, today) => label ? pdf.Label(batch, today) : pdf.Record(batch, laboratory, today));

    public async Task<string> PrintLabelAsync(ClaimsPrincipal principal, Guid id) =>
        Encoding.UTF8.GetString(await RenderBatchAsync(principal, id, "REQUEST_COCKTAIL_LABEL_PRINT",
            (pdf, batch, _, today) => Encoding.UTF8.GetBytes(pdf.PrintLabel(batch, today))));

    private async Task<byte[]> RenderBatchAsync(ClaimsPrincipal principal, Guid id, string action,
        Func<CocktailPdfService, CocktailBatch, string, DateTime, byte[]> render)
    {
        var actor = await Require(principal, "print");
        await using var db = await contexts.CreateDbContextAsync();
        var batch = await db.CocktailBatches.AsNoTracking().Include(b => b.Components).Include(b => b.Events)
            .AsSplitQuery().SingleOrDefaultAsync(b => b.Id == id) ?? throw new DocumentWorkflowException("No existe la preparación.");
        await VerifyBatchesAsync(db, [batch]);
        if (batch.Status == CocktailBatchStatus.RELEASED)
        {
            try { await CheckSourcesAsync(db, batch); }
            catch (DocumentWorkflowException ex) { batch.CurrentWarning = ex.Message; }
        }
        var laboratory = await db.SystemSettings.Where(s => s.Key == "Laboratory.OrganizationName").Select(s => s.Value).FirstOrDefaultAsync() ?? "QMSFlowDoc";
        var bytes = render(new CocktailPdfService(), batch, laboratory, Today);
        await Require(principal, "print");
        await CheckPermission(db, actor, "print");
        if (!await db.CocktailBatches.AsNoTracking().AnyAsync(b => b.Id == id && b.RevisionToken == batch.RevisionToken))
            throw new DbUpdateConcurrencyException("La preparación cambió durante la emisión.");
        if (batch.Status == CocktailBatchStatus.RELEASED && string.IsNullOrEmpty(batch.CurrentWarning)) await CheckSourcesAsync(db, batch);
        Audit(db, actor, action, id, "SHA-256 " + Convert.ToHexString(SHA256.HashData(bytes)));
        await db.SaveChangesAsync();
        return bytes;
    }

    public async Task<byte[]> ExportRecipeAsync(ClaimsPrincipal principal, Guid id)
    {
        var actor = await Require(principal, "print");
        await using var db = await contexts.CreateDbContextAsync();
        var recipe = await db.CocktailRecipes.AsNoTracking().SingleOrDefaultAsync(r => r.Id == id)
            ?? throw new DocumentWorkflowException("No existe la receta.");
        if (recipe.DefinitionHash != Hash(recipe.DefinitionJson)) throw new DocumentWorkflowException("La receta no coincide con su huella.");
        var d = Definition(recipe);
        var fields = new List<ControlledRecordField>
        {
            new("Nombre", d.Name), new("Dosis y escala", $"{d.DosePerTestUl} µL por determinación; escala habitual {d.DefaultTests}"),
            new("Conservación y estabilidad", $"{d.StorageConditions}\nLímite local: {d.StabilityDays} días desde preparación; siempre prevalece el componente que vence primero."),
            new("Preparación", d.PreparationInstructions), new("Titulación y estabilidad", d.StabilityAndTitrationReference + "\n" + d.EvidenceSnapshot),
            new("Criterios QC", d.QualityCriteria), new("Aprobación de receta", $"{recipe.ApprovedByName ?? "Pendiente"}; UTC {recipe.ApprovedUtc:O}")
        };
        fields.AddRange(d.Ingredients.Select(i => new ControlledRecordField(i.ReagentName + " · " + i.Fluorescence,
            $"Clon {i.Clone}; {i.VolumePerTestUl} µL por determinación; reactivo {i.ReagentId}")));
        var lab = await db.SystemSettings.Where(s => s.Key == "Laboratory.OrganizationName").Select(s => s.Value).FirstOrDefaultAsync() ?? "QMSFlowDoc";
        var bytes = new ControlledRecordPdfService().Create(new(lab, recipe.Code + " / v" + recipe.Version, "Receta de cóctel",
            recipe.Status.ToString(), "1.0", recipe.Id.ToString("N"), [new("Receta", "Composición y control", fields)]));
        await Require(principal, "print"); await CheckPermission(db, actor, "print");
        if (!await db.CocktailRecipes.AsNoTracking().AnyAsync(r => r.Id == id && r.RevisionToken == recipe.RevisionToken))
            throw new DbUpdateConcurrencyException();
        Audit(db, actor, "EXPORT_COCKTAIL_RECIPE_PDF", id, "SHA-256 " + Convert.ToHexString(SHA256.HashData(bytes)));
        await db.SaveChangesAsync(); return bytes;
    }
}
