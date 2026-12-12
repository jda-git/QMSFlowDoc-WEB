namespace QMSFlowDoc.Domain.Entities;

public enum CocktailRecipeStatus { DRAFT, APPROVED, OBSOLETE }
public enum CocktailBatchStatus { PENDING_QC, RELEASED, BLOCKED, CONSUMED, VOID }

public sealed class CocktailIngredient
{
    public Guid ReagentId { get; set; }
    public string ReagentName { get; set; } = "";
    public string Fluorescence { get; set; } = "";
    public string Clone { get; set; } = "";
    public decimal VolumePerTestUl { get; set; }
}

public sealed class CocktailRecipeDefinition
{
    public string Name { get; set; } = "";
    public int DefaultTests { get; set; } = 20;
    public decimal DosePerTestUl { get; set; }
    public int StabilityDays { get; set; }
    public string StorageConditions { get; set; } = "";
    public string PreparationInstructions { get; set; } = "";
    public string StabilityAndTitrationReference { get; set; } = "";
    public Guid? EvidenceVersionId { get; set; }
    public string EvidenceSnapshot { get; set; } = "";
    public string QualityCriteria { get; set; } = "";
    public List<CocktailIngredient> Ingredients { get; set; } = [];
}

public sealed class CocktailRecipe
{
    public Guid Id { get; set; }
    public string Code { get; set; } = "";
    public int Version { get; set; }
    public CocktailRecipeStatus Status { get; set; }
    public string DefinitionJson { get; set; } = "";
    public string DefinitionHash { get; set; } = "";
    public Guid RevisionToken { get; set; } = Guid.NewGuid();
    public Guid CreatedByUserId { get; set; }
    public string CreatedByName { get; set; } = "";
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public Guid? ApprovedByUserId { get; set; }
    public string? ApprovedByName { get; set; }
    public DateTime? ApprovedUtc { get; set; }
}

public sealed class CocktailBatch
{
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public string CurrentWarning { get; set; } = "";
    public Guid Id { get; set; }
    public Guid RecipeId { get; set; }
    public string LotNumber { get; set; } = "";
    public string RecipeCode { get; set; } = "";
    public int RecipeVersion { get; set; }
    public string RecipeSnapshot { get; set; } = "";
    public string PreparationHash { get; set; } = "";
    public DateTime PreparedOn { get; set; }
    public DateTime ExpiresOn { get; set; }
    public int RequestedTests { get; set; }
    public decimal ExcessPercent { get; set; }
    public decimal DosePerTestUl { get; set; }
    public decimal TotalVolumeUl { get; set; }
    public decimal RemainingVolumeUl { get; set; }
    public int TheoreticalTests { get; set; }
    public string Location { get; set; } = "";
    public string PreparationNotes { get; set; } = "";
    public Guid PreparedByUserId { get; set; }
    public string PreparedByName { get; set; } = "";
    public DateTime RecordedUtc { get; set; } = DateTime.UtcNow;
    public CocktailBatchStatus Status { get; set; }
    public Guid RevisionToken { get; set; } = Guid.NewGuid();
    public List<CocktailBatchComponent> Components { get; set; } = [];
    public List<CocktailBatchEvent> Events { get; set; } = [];
}

public sealed class CocktailBatchComponent
{
    public Guid Id { get; set; }
    public Guid BatchId { get; set; }
    public Guid ReagentId { get; set; }
    public Guid ReagentLotId { get; set; }
    public string ReagentName { get; set; } = "";
    public string Fluorescence { get; set; } = "";
    public string Clone { get; set; } = "";
    public string SourceLotNumber { get; set; } = "";
    public DateTime SourceExpiryOn { get; set; }
    public DateTime? SourceOpenedOn { get; set; }
    public DateTime EffectiveExpiryOn { get; set; }
    public decimal VolumeUl { get; set; }
}

public sealed class CocktailBatchEvent
{
    public Guid Id { get; set; }
    public Guid BatchId { get; set; }
    public string Kind { get; set; } = "";
    public int Sequence { get; set; }
    public CocktailBatchStatus OutcomeStatus { get; set; }
    public decimal RemainingVolumeUl { get; set; }
    public string ContentHash { get; set; } = "";
    public string Notes { get; set; } = "";
    public Guid UserId { get; set; }
    public string UserName { get; set; } = "";
    public DateTime RecordedUtc { get; set; } = DateTime.UtcNow;
    public decimal VolumeUl { get; set; }
    public Guid? EvidenceVersionId { get; set; }
    public string EvidenceSnapshot { get; set; } = "";
}
