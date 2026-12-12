namespace QMSFlowDoc.Domain.Entities;

public enum ExternalEditionStatus { DRAFT, ADOPTED, SUPERSEDED, WITHDRAWN, ANNULLED }
public enum ExternalReviewOutcome { CONFIRMED_CURRENT, UPDATE_REQUIRED, NO_LONGER_APPLICABLE, OWNER_REASSIGNED }
public sealed class ExternalDocumentCatalog
{
    public Guid Id { get; set; }
    public string CatalogCode { get; set; } = "";
    public string IdentityKey { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedByUserId { get; set; }
    public string CreatedByName { get; set; } = "";
    public List<ExternalDocumentEdition> Editions { get; set; } = new();
}
public sealed class ExternalDocumentDefinition
{
    public string Issuer { get; set; } = "";
    public string ExternalCode { get; set; } = "";
    public string Title { get; set; } = "";
    public string Edition { get; set; } = "";
    public DateTime? IssuedOn { get; set; }
    public string UndatedJustification { get; set; } = "";
    public string OfficialSource { get; set; } = "";
    public string AuthorizedLocation { get; set; } = "";
    public string LicenseAndAccess { get; set; } = "";
    public DateTime ConsultedOn { get; set; } = DateTime.Today;
    public Guid OwnerStaffId { get; set; }
    public Guid OwnerUserId { get; set; }
    public string OwnerName { get; set; } = "";
    public string Applicability { get; set; } = "";
    public List<Guid> AffectedInternalVersionIds { get; set; } = new();
    public string NoInternalReferencesReason { get; set; } = "";
    public string InternalReferencesSnapshot { get; set; } = "";
    public ExternalDocumentImpact Impact { get; set; } = new();
    public RestrictedEvidenceReference SourceEvidence { get; set; } = new();
}
public sealed class ExternalDocumentImpact
{
    public string PntAndPanels { get; set; } = "";
    public string ValidationAndReports { get; set; } = "";
    public string TrainingAndPortfolio { get; set; } = "";
    public string Risks { get; set; } = "";
    public string Implementation { get; set; } = "";
}
public sealed class ExternalDocumentEdition
{
    public Guid Id { get; set; }
    public Guid CatalogId { get; set; }
    public ExternalDocumentCatalog? Catalog { get; set; }
    public string RecordNumber { get; set; } = "";
    public string EditionKey { get; set; } = "";
    public string? Slot { get; set; } = "DRAFT";
    public ExternalEditionStatus Status { get; set; }
    public Guid RevisionToken { get; set; } = Guid.NewGuid();
    public string DefinitionJson { get; set; } = "{}";
    public string DefinitionHash { get; set; } = "";
    public DateTime NextReviewOn { get; set; }
    public Guid CreatedByUserId { get; set; }
    public string CreatedByName { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid? AdoptedByUserId { get; set; }
    public string? AdoptedByName { get; set; }
    public DateTime? AdoptedAt { get; set; }
    public string? AdoptionNotes { get; set; }
    public DateTime? EndedAt { get; set; }
    public string? EndedByName { get; set; }
    public string? EndReason { get; set; }
    public List<ExternalDocumentReview> Reviews { get; set; } = new();
}
public sealed class ExternalDocumentReviewForm
{
    public ExternalReviewOutcome Outcome { get; set; }
    public DateTime ConsultedOn { get; set; } = DateTime.Today;
    public string OfficialSourceChecked { get; set; } = "";
    public string ObservedEdition { get; set; } = "";
    public string Conclusion { get; set; } = "";
    public ExternalDocumentImpact Impact { get; set; } = new();
    public DateTime NextReviewOn { get; set; } = DateTime.Today.AddYears(1);
    public string Actions { get; set; } = "";
    public Guid? ActionOwnerStaffId { get; set; }
    public Guid? ActionOwnerUserId { get; set; }
    public string? ActionOwnerName { get; set; }
    public DateTime? ActionDueOn { get; set; }
    public RestrictedEvidenceReference Evidence { get; set; } = new();
    public bool OfficialSourceAndApplicabilityChecked { get; set; }
}
public sealed class ExternalDocumentReview
{
    public Guid Id { get; set; }
    public Guid EditionId { get; set; }
    public ExternalDocumentEdition? Edition { get; set; }
    public Guid RevisionToken { get; set; } = Guid.NewGuid();
    public string RecordNumber { get; set; } = "";
    public string FormJson { get; set; } = "{}";
    public string EditionSnapshot { get; set; } = "";
    public DateTime ConfirmedAt { get; set; } = DateTime.UtcNow;
    public Guid ConfirmedByUserId { get; set; }
    public string ConfirmedByName { get; set; } = "";
    public DateTime? ResolvedAt { get; set; }
    public string? ResolvedByName { get; set; }
    public string? ResolutionEvidenceJson { get; set; }
    public string? ResolutionNotes { get; set; }
}
