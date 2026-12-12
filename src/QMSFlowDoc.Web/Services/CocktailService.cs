using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.DocumentStorage;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Infrastructure.Services.Documents;

namespace QMSFlowDoc.Web.Services;

public sealed record CocktailReagentChoice(Guid Id, string Name, string Fluorescence);
public sealed record CocktailLotChoice(Guid Id, Guid ReagentId, string LotNumber, DateTime ExpiryOn,
    DateTime? OpenedOn, DateTime? OpenExpiryOn, int? OpenShelfLifeDays);
public sealed class CocktailLotSelection
{
    public Guid ReagentId { get; set; }
    public Guid LotId { get; set; }
    public DateTime? OpenedOn { get; set; }
}
public sealed class CocktailPreparation
{
    public Guid RecipeId { get; set; }
    public Guid RecipeToken { get; set; }
    public DateTime PreparedOn { get; set; } = DateTime.Today;
    public DateTime? ExpiresOn { get; set; }
    public int Tests { get; set; }
    public decimal ExcessPercent { get; set; }
    public string Location { get; set; } = "";
    public string Notes { get; set; } = "";
    public bool VolumesAndIdentityChecked { get; set; }
    public List<CocktailLotSelection> Lots { get; set; } = [];
}
public sealed record CocktailPlan(IReadOnlyList<decimal> ComponentVolumes, decimal TotalUl, int TheoreticalTests);
public sealed record CocktailView(ControlledRecordActor Actor, IReadOnlyList<CocktailRecipe> Recipes,
    IReadOnlyList<CocktailBatch> Batches, IReadOnlyList<CocktailReagentChoice> Reagents,
    IReadOnlyList<CocktailLotChoice> ActiveLots, IReadOnlyList<SupplierEvidenceOption> Documents);

public sealed partial class CocktailService(IDbContextFactory<QmsDbContext> contexts, ControlledRecordAccessService access,
    UserManager<ApplicationUser> users, IDocumentStorageService storage, TimeProvider clock)
{
    private DateTime Today => clock.GetLocalNow().Date;
    private DateTime Now => clock.GetUtcNow().UtcDateTime;
    public static CocktailRecipeDefinition Definition(CocktailRecipe recipe) =>
        JsonSerializer.Deserialize<CocktailRecipeDefinition>(recipe.DefinitionJson) ?? throw new DocumentWorkflowException("No se puede leer la receta.");
    public static CocktailRecipeDefinition Definition(CocktailBatch batch) =>
        JsonSerializer.Deserialize<CocktailRecipeDefinition>(batch.RecipeSnapshot) ?? throw new DocumentWorkflowException("No se puede leer la receta del lote.");
    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(value)));
    private static void Required(string? value, string label, int max = 4000) => DocumentReviewPolicy.Required(value, label, max);

    public async Task<CocktailView> ReadAsync(ClaimsPrincipal principal)
    {
        var actor = await Require(principal);
        await using var db = await contexts.CreateDbContextAsync();
        var reagents = await db.Reagents.AsNoTracking().Where(r => r.Status == ReagentStatus.ACTIVO).OrderBy(r => r.Name).ToListAsync();
        var lots = await db.ReagentLots.AsNoTracking().Where(l => (l.Status == LotStatus.IN_USE || l.Status == LotStatus.RELEASED) && l.AvailableQty > 0).ToListAsync();
        var usedReleased = await ActiveFromConsumptionAsync(db, lots.Where(l => l.Status == LotStatus.RELEASED).Select(l => l.ReagentId).Distinct().ToList(), Today);
        var active = lots.Where(l => (l.Status == LotStatus.IN_USE || usedReleased.Contains(l.Id))
            && reagents.Any(r => r.Id == l.ReagentId) && l.ExpiryDate.Date >= Today
            && (!l.OpenExpiryDate.HasValue || l.OpenExpiryDate.Value.Date >= Today));
        var documents = new List<SupplierEvidenceOption>();
        if ((await access.GetAsync(principal, "Documents"))?.Permissions.CanRead == true)
            documents = await (from v in db.DocumentVersions.AsNoTracking() join d in db.Documents.AsNoTracking() on v.DocumentId equals d.Id
                where d.Status == DocumentStatus.APPROVED && v.IsCurrent && !v.IsCandidate && v.ApprovedByUserId != null
                    && v.ApprovalDate <= Now && v.EffectiveFrom <= Now && v.UrgentValidUntil == null
                    && (d.NextReviewDue == null || d.NextReviewDue >= Today) && v.MimeType == "application/pdf"
                orderby d.DocCode select new SupplierEvidenceOption(v.Id, d.DocCode + " · " + d.Title + " · v" + v.VersionLabel)).ToListAsync();
        var batches = await db.CocktailBatches.AsNoTracking().Include(b => b.Components).Include(b => b.Events)
            .AsSplitQuery().OrderByDescending(b => b.RecordedUtc).ToListAsync();
        await VerifyBatchesAsync(db, batches);
        foreach (var batch in batches.Where(b => b.Status == CocktailBatchStatus.RELEASED && b.ExpiresOn >= Today))
        {
            try { await CheckSourcesAsync(db, batch); }
            catch (DocumentWorkflowException ex) { batch.CurrentWarning = ex.Message; }
        }
        return new(actor, await db.CocktailRecipes.AsNoTracking().OrderBy(r => r.Code).ThenByDescending(r => r.Version).ToListAsync(), batches,
            reagents.Select(r => new CocktailReagentChoice(r.Id, r.Name, r.Fluorescence ?? "")).ToList(),
            active.Select(l => new CocktailLotChoice(l.Id, l.ReagentId, l.LotNumber, l.ExpiryDate.Date, l.OpenedDate,
                l.OpenExpiryDate, reagents.Single(r => r.Id == l.ReagentId).OpenShelfLifeDays)).ToList(), documents);
    }

    public static CocktailPlan Plan(CocktailRecipeDefinition definition, int tests, decimal excess)
    {
        Validate(definition);
        if (tests is < 1 or > 100000 || excess is < 0 or > 50)
            throw new DocumentWorkflowException("Indique de 1 a 100000 determinaciones y un exceso de 0 a 50 %.");
        var volumes = definition.Ingredients.Select(i => decimal.Round(i.VolumePerTestUl * tests * (1 + excess / 100), 3, MidpointRounding.AwayFromZero)).ToList();
        var total = volumes.Sum();
        var theoretical = checked((int)decimal.Floor(total / definition.DosePerTestUl));
        return new(volumes, total, theoretical);
    }

    public static void Validate(CocktailRecipeDefinition definition)
    {
        Required(definition.Name, "nombre de la receta", 160);
        Required(definition.StorageConditions, "condiciones de conservación", 1000);
        Required(definition.PreparationInstructions, "instrucciones y orden de adición");
        Required(definition.StabilityAndTitrationReference, "referencia a titulación/validación y estabilidad local");
        Required(definition.QualityCriteria, "criterios de aceptación del QC de cada preparación");
        if (definition.DefaultTests is < 1 or > 100000 || definition.StabilityDays is < 0 or > 365)
            throw new DocumentWorkflowException("Indique determinaciones válidas y una estabilidad local de 0 a 365 días (0: solo el día de preparación).");
        if (definition.Ingredients is null || definition.Ingredients.Count is < 1 or > 60
            || definition.Ingredients.Select(i => i.ReagentId).Distinct().Count() != definition.Ingredients.Count)
            throw new DocumentWorkflowException("La receta necesita de 1 a 60 componentes distintos; incluya el tampón si forma parte de la mezcla.");
        foreach (var ingredient in definition.Ingredients)
        {
            if (ingredient.ReagentId == Guid.Empty || ingredient.VolumePerTestUl <= 0 || ingredient.VolumePerTestUl > 10000
                || decimal.Round(ingredient.VolumePerTestUl, 3) != ingredient.VolumePerTestUl || ingredient.Clone?.Length > 100)
                throw new DocumentWorkflowException("Seleccione cada reactivo e indique su volumen por determinación en µL, con hasta 3 decimales.");
        }
        if (definition.DosePerTestUl <= 0 || definition.DosePerTestUl > 100000
            || definition.Ingredients.Sum(i => i.VolumePerTestUl) != definition.DosePerTestUl)
            throw new DocumentWorkflowException("La dosis de mezcla por determinación debe coincidir con la suma de los componentes; añada el tampón como componente, sin dilución implícita.");
    }

    public async Task<Guid> SaveRecipeAsync(ClaimsPrincipal principal, Guid id, Guid token, string code,
        CocktailRecipeDefinition input, string reason)
    {
        var actor = await Require(principal, id == Guid.Empty ? "create" : "edit");
        Required(code, "código de receta", 60); Required(reason, "motivo");
        code = code.Trim().ToUpperInvariant();
        if (code.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not '-' and not '_' and not '.'))
            throw new DocumentWorkflowException("El código admite letras sin tildes, números, guion, punto y guion bajo.");
        var definition = JsonSerializer.Deserialize<CocktailRecipeDefinition>(JsonSerializer.Serialize(input))!;
        Validate(definition);
        await using var db = await contexts.CreateDbContextAsync();
        await using var tx = await db.Database.BeginTransactionAsync();
        await CheckPermission(db, actor, id == Guid.Empty ? "create" : "edit");
        CocktailRecipe recipe;
        if (id == Guid.Empty)
        {
            if (await db.CocktailRecipes.AnyAsync(r => r.Code == code && r.Status == CocktailRecipeStatus.DRAFT))
                throw new DocumentWorkflowException("Ya hay un borrador con ese código; edítelo antes de crear otra revisión.");
            recipe = new() { Id = Guid.NewGuid(), Code = code, Version = (await db.CocktailRecipes.Where(r => r.Code == code)
                .Select(r => (int?)r.Version).MaxAsync() ?? 0) + 1, CreatedByUserId = actor.UserId, CreatedByName = actor.Name, CreatedUtc = Now };
            db.CocktailRecipes.Add(recipe);
        }
        else
        {
            recipe = await RecipeAsync(db, id, token);
            if (recipe.Status != CocktailRecipeStatus.DRAFT || recipe.Code != code)
                throw new DocumentWorkflowException("Solo se edita el borrador, sin cambiar su código. Para una receta aprobada, cree otra revisión.");
        }
        await ResolveIngredients(db, definition);
        definition.EvidenceSnapshot = ""; // Never trust document metadata sent by the browser.
        recipe.DefinitionJson = JsonSerializer.Serialize(definition); recipe.DefinitionHash = Hash(recipe.DefinitionJson);
        recipe.RevisionToken = Guid.NewGuid();
        Audit(db, actor, id == Guid.Empty ? "CREATE_COCKTAIL_RECIPE" : "EDIT_COCKTAIL_RECIPE", recipe.Id,
            reason + "; definición " + recipe.DefinitionHash);
        await db.SaveChangesAsync(); await tx.CommitAsync(); return recipe.Id;
    }

    public async Task ApproveRecipeAsync(ClaimsPrincipal principal, Guid id, Guid token, string password, string reason)
    {
        var actor = await Require(principal, "approve"); Required(reason, "dictamen de aprobación de la receta");
        await using var db = await contexts.CreateDbContextAsync();
        await Confirm(db, actor, password); await using var tx = await db.Database.BeginTransactionAsync();
        await CheckPermission(db, actor, "approve");
        var recipe = await RecipeAsync(db, id, token);
        if (recipe.Status != CocktailRecipeStatus.DRAFT) throw new DocumentWorkflowException("Solo se aprueba una receta en borrador.");
        var definition = Definition(recipe); Validate(definition); await ResolveIngredients(db, definition, verifySnapshot: true);
        definition.EvidenceSnapshot = await EvidenceAsync(db, actor, definition.EvidenceVersionId);
        foreach (var previous in await db.CocktailRecipes.Where(r => r.Code == recipe.Code && r.Status == CocktailRecipeStatus.APPROVED).ToListAsync())
        {
            previous.Status = CocktailRecipeStatus.OBSOLETE; previous.RevisionToken = Guid.NewGuid();
        }
        recipe.DefinitionJson = JsonSerializer.Serialize(definition); recipe.DefinitionHash = Hash(recipe.DefinitionJson);
        recipe.Status = CocktailRecipeStatus.APPROVED; recipe.ApprovedByUserId = actor.UserId; recipe.ApprovedByName = actor.Name;
        recipe.ApprovedUtc = Now; recipe.RevisionToken = Guid.NewGuid();
        Audit(db, actor, "APPROVE_COCKTAIL_RECIPE", recipe.Id, reason + "; definición " + recipe.DefinitionHash);
        await db.SaveChangesAsync(); await tx.CommitAsync();
    }

    public async Task ObsoleteRecipeAsync(ClaimsPrincipal principal, Guid id, Guid token, string password, string reason)
    {
        var actor = await Require(principal, "approve"); Required(reason, "motivo de retirada de receta");
        await using var db = await contexts.CreateDbContextAsync(); await Confirm(db, actor, password);
        var recipe = await RecipeAsync(db, id, token);
        recipe.Status = CocktailRecipeStatus.OBSOLETE; recipe.RevisionToken = Guid.NewGuid();
        Audit(db, actor, "OBSOLETE_COCKTAIL_RECIPE", recipe.Id, reason);
        await db.SaveChangesAsync();
    }

    public async Task<Guid> PrepareAsync(ClaimsPrincipal principal, CocktailPreparation input, string password)
    {
        var actor = await Require(principal, "create");
        Required(input.Location, "ubicación del cóctel", 300); Required(input.Notes, "comprobaciones de preparación");
        if (!input.VolumesAndIdentityChecked)
            throw new DocumentWorkflowException("Confirme identidad, pipeteo y volumen disponible: el stock de origen se cuenta en viales, no en µL.");
        if (input.PreparedOn == default || input.PreparedOn.Date > Today || !input.ExpiresOn.HasValue
            || input.ExpiresOn.Value.Date < Today || input.ExpiresOn.Value.Date < input.PreparedOn.Date)
            throw new DocumentWorkflowException("Indique preparación real no futura y caducidad manual no vencida. La fecha de registro se conserva por separado.");
        await using var db = await contexts.CreateDbContextAsync(); await Confirm(db, actor, password);
        await using var tx = await db.Database.BeginTransactionAsync(); await CheckPermission(db, actor, "create");
        var recipe = await RecipeAsync(db, input.RecipeId, input.RecipeToken);
        if (recipe.Status != CocktailRecipeStatus.APPROVED) throw new DocumentWorkflowException("Seleccione una receta aprobada, no obsoleta.");
        if (recipe.ApprovedUtc is null || input.PreparedOn.Date < recipe.ApprovedUtc.Value.ToLocalTime().Date)
            throw new DocumentWorkflowException("La preparación no puede preceder a la aprobación de esta receta.");
        var definition = Definition(recipe);
        var plan = Plan(definition, input.Tests, input.ExcessPercent);
        await ResolveIngredients(db, definition, verifySnapshot: true);
        if (input.Lots is null || input.Lots.Count != definition.Ingredients.Count
            || input.Lots.Select(l => l.ReagentId).Distinct().Count() != input.Lots.Count)
            throw new DocumentWorkflowException("Seleccione un lote en uso para cada componente, sin duplicidades.");
        var batch = new CocktailBatch { Id = Guid.NewGuid(), RecipeId = recipe.Id, RecipeCode = recipe.Code, RecipeVersion = recipe.Version,
            RecipeSnapshot = recipe.DefinitionJson, PreparedOn = input.PreparedOn.Date, ExpiresOn = input.ExpiresOn.Value.Date,
            RequestedTests = input.Tests, ExcessPercent = input.ExcessPercent, DosePerTestUl = definition.DosePerTestUl,
            TotalVolumeUl = plan.TotalUl, RemainingVolumeUl = plan.TotalUl, TheoreticalTests = plan.TheoreticalTests,
            Location = input.Location.Trim(), PreparationNotes = input.Notes.Trim(), PreparedByUserId = actor.UserId,
            PreparedByName = actor.Name, RecordedUtc = Now };
        batch.LotNumber = "MX-" + Today.ToString("yyyyMMdd") + "-" + batch.Id.ToString("N")[..12].ToUpperInvariant();
        var limit = batch.PreparedOn.AddDays(definition.StabilityDays);
        HashSet<Guid>? usedReleased = null;
        foreach (var (ingredient, index) in definition.Ingredients.Select((value, index) => (value, index)))
        {
            var selection = input.Lots.SingleOrDefault(l => l.ReagentId == ingredient.ReagentId)
                ?? throw new DocumentWorkflowException("Falta un componente.");
            var reagent = await db.Reagents.AsNoTracking().SingleAsync(r => r.Id == ingredient.ReagentId);
            var lot = await db.ReagentLots.SingleOrDefaultAsync(l => l.Id == selection.LotId && l.ReagentId == reagent.Id)
                ?? throw new DocumentWorkflowException("El lote seleccionado no pertenece al reactivo.");
            if (lot.Status == LotStatus.RELEASED && usedReleased is null)
                usedReleased = await ActiveFromConsumptionAsync(db, definition.Ingredients.Select(i => i.ReagentId).ToList(), batch.PreparedOn);
            if ((lot.Status != LotStatus.IN_USE && (lot.Status != LotStatus.RELEASED || !usedReleased!.Contains(lot.Id)))
                || lot.AvailableQty <= 0 || lot.ReceivedDate.Date > batch.PreparedOn)
                throw new DocumentWorkflowException($"{reagent.Name}: seleccione un lote en uso, con viales disponibles y recibido antes de preparar.");
            var opened = lot.OpenedDate?.Date ?? selection.OpenedOn?.Date;
            if (opened.HasValue && (opened.Value > batch.PreparedOn || opened.Value < lot.ReceivedDate.Date))
                throw new DocumentWorkflowException($"{reagent.Name}: fecha de apertura incoherente con recepción/preparación.");
            if (reagent.OpenShelfLifeDays.HasValue && !opened.HasValue)
                throw new DocumentWorkflowException($"{reagent.Name}: registre la fecha de apertura para calcular su caducidad.");
            var effective = lot.ExpiryDate.Date;
            if (lot.OpenExpiryDate.HasValue && lot.OpenExpiryDate.Value.Date < effective) effective = lot.OpenExpiryDate.Value.Date;
            if (opened.HasValue && reagent.OpenShelfLifeDays.HasValue)
            {
                var days = reagent.OpenShelfLifeDays.Value;
                if (days < 0) throw new DocumentWorkflowException($"{reagent.Name}: el plazo tras apertura del maestro no es válido.");
                if (days < (effective - opened.Value).TotalDays) effective = opened.Value.AddDays(days);
            }
            if (effective < Today || effective < batch.PreparedOn)
                throw new DocumentWorkflowException($"{reagent.Name}: el lote está caducado, incluida la estabilidad tras apertura.");
            if (effective < limit) limit = effective;
            if (lot.OpenedDate is null && opened.HasValue)
            {
                lot.OpenedDate = opened;
                if (reagent.OpenShelfLifeDays.HasValue) lot.OpenExpiryDate = effective;
                Audit(db, actor, "RECORD_COCKTAIL_SOURCE_OPENING", lot.Id, "Apertura declarada al preparar " + batch.LotNumber + ": " + opened.Value.ToString("yyyy-MM-dd"));
            }
            batch.Components.Add(new() { Id = Guid.NewGuid(), BatchId = batch.Id, ReagentId = reagent.Id, ReagentLotId = lot.Id,
                ReagentName = ingredient.ReagentName, Fluorescence = ingredient.Fluorescence, Clone = ingredient.Clone,
                SourceLotNumber = lot.LotNumber, SourceExpiryOn = lot.ExpiryDate.Date, SourceOpenedOn = opened,
                EffectiveExpiryOn = effective, VolumeUl = plan.ComponentVolumes[index] });
        }
        if (batch.ExpiresOn > limit)
            throw new DocumentWorkflowException("La caducidad manual no puede superar " + limit.ToString("dd/MM/yyyy") + " (estabilidad local y componente que vence primero).");
        batch.PreparationHash = PreparationHash(batch);
        db.CocktailBatches.Add(batch);
        AddEvent(db, batch, actor, "PREPARE", input.Notes + "; volúmenes e identidad comprobados. Stock de origen en viales sin descuento fraccionario.");
        await db.SaveChangesAsync(); await tx.CommitAsync(); return batch.Id;
    }

    public async Task DecideBatchAsync(ClaimsPrincipal principal, Guid id, Guid token, string operation,
        string notes, string password, Guid? evidenceVersionId = null, bool qualityPassed = false, int testsUsed = 0)
    {
        if (operation is not ("RELEASE" or "BLOCK" or "VOID" or "USE"))
            throw new DocumentWorkflowException("Operación de cóctel no reconocida.");
        var actor = await Require(principal, operation == "USE" ? "edit" : operation == "VOID" ? "delete" : "approve");
        if (operation == "VOID" && !actor.IsAdmin) throw new UnauthorizedAccessException("Solo Administración anula una preparación.");
        Required(notes, "resultado, evidencia y motivo de la actuación");
        await using var db = await contexts.CreateDbContextAsync(); await Confirm(db, actor, password);
        await using var tx = await db.Database.BeginTransactionAsync();
        await CheckPermission(db, actor, operation == "USE" ? "edit" : operation == "VOID" ? "delete" : "approve");
        var batch = await db.CocktailBatches.Include(b => b.Components).Include(b => b.Events).AsSplitQuery().SingleOrDefaultAsync(b => b.Id == id)
            ?? throw new DocumentWorkflowException("No existe el lote de cóctel.");
        if (batch.RevisionToken != token) throw new DbUpdateConcurrencyException();
        await VerifyBatchesAsync(db, [batch]);
        if (batch.Status is CocktailBatchStatus.VOID or CocktailBatchStatus.CONSUMED)
            throw new DocumentWorkflowException("El lote está anulado o agotado; su historial se conserva.");
        var evidence = "";
        decimal volume = 0;
        if (operation is "RELEASE" or "USE")
        {
            if (batch.ExpiresOn < Today || batch.PreparedOn > Today) throw new DocumentWorkflowException("El cóctel está caducado o su preparación aún no ha tenido lugar.");
            await CheckSourcesAsync(db, batch);
        }
        switch (operation)
        {
            case "RELEASE":
                if (batch.Status == CocktailBatchStatus.RELEASED) throw new DocumentWorkflowException("El lote ya está liberado.");
                if (!qualityPassed) throw new DocumentWorkflowException("Registre QC conforme y su comparación/evidencia antes de liberar.");
                evidence = await EvidenceAsync(db, actor, evidenceVersionId);
                batch.Status = CocktailBatchStatus.RELEASED;
                break;
            case "BLOCK": batch.Status = CocktailBatchStatus.BLOCKED; break;
            case "VOID": batch.Status = CocktailBatchStatus.VOID; break;
            case "USE":
                if (batch.Status != CocktailBatchStatus.RELEASED || testsUsed < 1)
                    throw new DocumentWorkflowException("Solo se registran determinaciones de un lote liberado, con cantidad positiva.");
                volume = checked(batch.DosePerTestUl * testsUsed);
                if (volume > batch.RemainingVolumeUl) throw new DocumentWorkflowException("No hay volumen teórico suficiente en el cóctel.");
                batch.RemainingVolumeUl -= volume;
                if (batch.RemainingVolumeUl < batch.DosePerTestUl) batch.Status = CocktailBatchStatus.CONSUMED;
                break;
        }
        batch.RevisionToken = Guid.NewGuid();
        AddEvent(db, batch, actor, operation, notes, volume, evidenceVersionId, evidence);
        await db.SaveChangesAsync(); await tx.CommitAsync();
    }

    private async Task CheckSourcesAsync(QmsDbContext db, CocktailBatch batch)
    {
        foreach (var component in batch.Components)
        {
            var reagent = await db.Reagents.AsNoTracking().SingleOrDefaultAsync(r => r.Id == component.ReagentId);
            var lot = await db.ReagentLots.AsNoTracking().SingleOrDefaultAsync(l => l.Id == component.ReagentLotId);
            // A source may be consumed after mixing. Blocking/recall/expiry still requires investigation.
            if (reagent is null || reagent.Status != ReagentStatus.ACTIVO || lot is null
                || lot.Status is LotStatus.BLOCKED or LotStatus.RECALLED or LotStatus.QUARANTINE or LotStatus.EXPIRED
                || lot.ExpiryDate.Date < Today || lot.OpenExpiryDate?.Date < Today || component.EffectiveExpiryOn < Today)
                throw new DocumentWorkflowException(component.ReagentName + ": fuente bloqueada, retirada, caducada o no disponible; investigue antes del uso.");
        }
    }

    // Compatibility with historical stock: the inventory's "Reactivos en Activo" uses
    // the day's OUT movements or the last previous OUT if there was no consumption that day.
    // Only genuine negative consumptions and otherwise usable lots are accepted.
    private async Task<HashSet<Guid>> ActiveFromConsumptionAsync(QmsDbContext db, List<Guid> reagentIds, DateTime day)
    {
        if (reagentIds.Count == 0) return [];
        var start = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(day.Date, DateTimeKind.Unspecified), clock.LocalTimeZone);
        var end = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(day.Date.AddDays(1), DateTimeKind.Unspecified), clock.LocalTimeZone);
        var cut = Now;
        var movements = await db.InventoryMovements.AsNoTracking().Where(m => m.MovementType == InventoryMovementType.OUT
            && m.Qty < 0 && reagentIds.Contains(m.ReagentId) && m.MovedAt < end && m.MovedAt <= cut)
            .Select(m => new { m.Id, m.ReagentId, m.ReagentLotId, m.MovedAt }).ToListAsync();
        return movements.GroupBy(m => m.ReagentId).SelectMany(group =>
        {
            var today = group.Where(m => m.MovedAt >= start).ToList();
            return today.Count > 0 ? today : group.OrderByDescending(m => m.MovedAt).ThenByDescending(m => m.Id).Take(1);
        }).Where(m => m.ReagentLotId.HasValue).Select(m => m.ReagentLotId!.Value).ToHashSet();
    }

    private async Task ResolveIngredients(QmsDbContext db, CocktailRecipeDefinition definition, bool verifySnapshot = false)
    {
        foreach (var ingredient in definition.Ingredients)
        {
            var reagent = await db.Reagents.AsNoTracking().SingleOrDefaultAsync(r => r.Id == ingredient.ReagentId && r.Status == ReagentStatus.ACTIVO)
                ?? throw new DocumentWorkflowException("Un componente no está activo en el catálogo de Reactivos.");
            if (verifySnapshot && (ingredient.ReagentName != reagent.Name || ingredient.Fluorescence != (reagent.Fluorescence ?? "")))
                throw new DocumentWorkflowException("La identidad de un componente cambió en el catálogo; revise la receta antes de preparar.");
            ingredient.ReagentName = reagent.Name; ingredient.Fluorescence = reagent.Fluorescence ?? "";
        }
    }

    private async Task<string> EvidenceAsync(QmsDbContext db, ControlledRecordActor actor, Guid? id)
    {
        if (!id.HasValue || id == Guid.Empty) return "";
        await DocumentControlSupport.PermissionAsync(db, actor.UserId, "Documents", p => p.CanRead);
        var v = await db.DocumentVersions.AsNoTracking().SingleOrDefaultAsync(v => v.Id == id);
        var d = v is null ? null : await db.Documents.AsNoTracking().SingleOrDefaultAsync(d => d.Id == v.DocumentId);
        if (d is null || v is null || d.Status != DocumentStatus.APPROVED || !v.IsCurrent || v.IsCandidate
            || v.ApprovedByUserId is null || v.ApprovalDate is null || v.ApprovalDate > Now || v.EffectiveFrom is null
            || v.EffectiveFrom > Now || v.UrgentValidUntil.HasValue || d.NextReviewDue?.Date < Today || v.MimeType != "application/pdf")
            throw new DocumentWorkflowException("Seleccione una evidencia PDF aprobada y vigente.");
        await DocumentControlSupport.VerifyFileAsync(storage, v);
        return $"{d.DocCode} · {d.Title} · v{v.VersionLabel}; versión {v.Id}; SHA-256 {v.Sha256}";
    }

    private static async Task<CocktailRecipe> RecipeAsync(QmsDbContext db, Guid id, Guid token)
    {
        var recipe = await db.CocktailRecipes.SingleOrDefaultAsync(r => r.Id == id) ?? throw new DocumentWorkflowException("No existe la receta.");
        if (recipe.RevisionToken != token) throw new DbUpdateConcurrencyException();
        if (recipe.DefinitionHash != Hash(recipe.DefinitionJson)) throw new DocumentWorkflowException("La receta no coincide con su huella.");
        return recipe;
    }
    private Task<ControlledRecordActor> Require(ClaimsPrincipal principal, string op = "read") =>
        access.RequireAsync(principal, "Inventory", p => op switch { "create" => p.CanCreate, "edit" => p.CanEdit,
            "approve" => p.CanApprove, "delete" => p.CanDelete, "print" => p.CanPrint, _ => p.CanRead });
    private static async Task CheckPermission(QmsDbContext db, ControlledRecordActor actor, string op) =>
        _ = await DocumentControlSupport.PermissionAsync(db, actor.UserId, "Inventory", p => op switch { "create" => p.CanCreate,
            "edit" => p.CanEdit, "approve" => p.CanApprove, "delete" => p.CanDelete, "print" => p.CanPrint, _ => p.CanRead });
    private static Task Confirm(QmsDbContext db, ControlledRecordActor actor, string password, UserManager<ApplicationUser> users) =>
        DocumentControlSupport.ConfirmAsync(db, users, actor.UserId, password);
    private Task Confirm(QmsDbContext db, ControlledRecordActor actor, string password) => Confirm(db, actor, password, users);
    private static void Audit(QmsDbContext db, ControlledRecordActor actor, string action, Guid id, string reason) =>
        DocumentControlSupport.Audit(db, actor.UserId, actor.Name, action, "ReagentCocktail", id, reason);
    private void AddEvent(QmsDbContext db, CocktailBatch batch, ControlledRecordActor actor, string kind, string notes,
        decimal volume = 0, Guid? evidenceId = null, string evidence = "")
    {
        var entry = new CocktailBatchEvent { Id = Guid.NewGuid(), BatchId = batch.Id, Kind = kind, Notes = notes.Trim(), UserId = actor.UserId,
            UserName = actor.Name, RecordedUtc = Now, VolumeUl = volume, EvidenceVersionId = evidenceId, EvidenceSnapshot = evidence,
            Sequence = (db.CocktailBatchEvents.Where(e => e.BatchId == batch.Id).Select(e => (int?)e.Sequence).Max() ?? 0) + 1,
            OutcomeStatus = batch.Status, RemainingVolumeUl = batch.RemainingVolumeUl };
        entry.ContentHash = EventHash(entry, batch.PreparationHash);
        db.CocktailBatchEvents.Add(entry);
        DocumentControlSupport.Audit(db, actor.UserId, actor.Name, "COCKTAIL_" + kind, nameof(CocktailBatchEvent), entry.Id,
            batch.Id + "; " + entry.ContentHash + "; " + notes);
    }

    private static string PreparationHash(CocktailBatch batch) => Hash(JsonSerializer.Serialize(new
    {
        batch.Id, batch.RecipeId, batch.LotNumber, batch.RecipeCode, batch.RecipeVersion, batch.RecipeSnapshot,
        Prepared = batch.PreparedOn.Ticks, Expires = batch.ExpiresOn.Ticks, batch.RequestedTests,
        Excess = Numeric(batch.ExcessPercent), Dose = Numeric(batch.DosePerTestUl), Total = Numeric(batch.TotalVolumeUl),
        batch.TheoreticalTests, batch.Location, batch.PreparationNotes, batch.PreparedByUserId, batch.PreparedByName,
        Recorded = batch.RecordedUtc.Ticks, Components = batch.Components.OrderBy(c => c.Id).Select(c => new
        {
            c.Id, c.BatchId, c.ReagentId, c.ReagentLotId, c.ReagentName, c.Fluorescence, c.Clone, c.SourceLotNumber,
            Expires = c.SourceExpiryOn.Ticks, Opened = c.SourceOpenedOn?.Ticks, Effective = c.EffectiveExpiryOn.Ticks,
            Volume = Numeric(c.VolumeUl)
        }).ToList()
    }));
    private static string EventHash(CocktailBatchEvent entry, string preparationHash) => Hash(JsonSerializer.Serialize(new
    {
        entry.Id, entry.BatchId, entry.Kind, entry.Sequence, entry.OutcomeStatus, Remaining = Numeric(entry.RemainingVolumeUl), entry.Notes,
        entry.UserId, entry.UserName, Recorded = entry.RecordedUtc.Ticks, Volume = Numeric(entry.VolumeUl), entry.EvidenceVersionId, entry.EvidenceSnapshot, preparationHash
    }));
    private static string Numeric(decimal value) => value.ToString("0.############################", System.Globalization.CultureInfo.InvariantCulture);
    private static async Task VerifyBatchesAsync(QmsDbContext db, IReadOnlyList<CocktailBatch> batches)
    {
        if (batches.Count == 0) return;
        var audit = await db.AuditLogs.AsNoTracking().Where(a => a.EntityType == nameof(CocktailBatchEvent)).ToListAsync();
        foreach (var batch in batches)
        {
            if (batch.PreparationHash != PreparationHash(batch))
                throw new DocumentWorkflowException("La preparación del cóctel no coincide con su huella. Investigue su integridad.");
            var sequence = batch.Events.OrderBy(e => e.Sequence).ToList();
            var expectedAudit = audit.Where(a => a.Reason != null && a.Reason.StartsWith(batch.Id.ToString() + "; ", StringComparison.Ordinal)).ToList();
            if (sequence.Count == 0 || expectedAudit.Count != sequence.Count)
                throw new DocumentWorkflowException("El historial del cóctel no corresponde a su auditoría.");
            for (var i = 0; i < sequence.Count; i++)
            {
                var entry = sequence[i];
                if (entry.Sequence != i + 1 || entry.ContentHash != EventHash(entry, batch.PreparationHash)
                    || !expectedAudit.Any(a => a.EntityId == entry.Id && a.Reason!.Contains("; " + entry.ContentHash + "; ", StringComparison.Ordinal)))
                    throw new DocumentWorkflowException("La actuación del cóctel no corresponde a su evidencia auditada.");
            }
            if (sequence[^1].OutcomeStatus != batch.Status || sequence[^1].RemainingVolumeUl != batch.RemainingVolumeUl)
                throw new DocumentWorkflowException("El estado o volumen del cóctel no corresponde a su última actuación.");
        }
    }
}
