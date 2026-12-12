namespace QMSFlowDoc.Domain.Entities;

public enum IqcSessionFactKind { CONTROL = 0, USE_INTERVAL = 1, CANCELLATION = 2, REVIEW = 3 }
public enum IqcSessionOutcome { CONFORMING = 0, FAILED = 1, NOT_EVALUABLE = 2 }

/// <summary>One planned working day per cytometer. Source plan is never silently rescheduled.</summary>
public sealed class IqcScheduledSession
{
    public Guid Id { get; set; }
    public Guid EquipmentId { get; set; }
    public string EquipmentLabel { get; set; } = "";
    public DateTime ScheduledDate { get; set; }
    public DateTime QcRequiredBeforeLocal { get; set; }
    public string TimeZoneId { get; set; } = "Europe/Madrid";
    public string ProcedureReference { get; set; } = "";
    public string RequiredControlsJson { get; set; } = "[]";
    public string PlanningEvidence { get; set; } = "";
    public string PlanningNotes { get; set; } = "";
    public DateTime CreatedAtUtc { get; set; }
    public Guid CreatedByUserId { get; set; }
    public string CreatedByName { get; set; } = "";
    public Guid RevisionToken { get; set; } = Guid.NewGuid();
    public List<IqcSessionFact> Facts { get; set; } = new();
    public List<IqcSessionRevision> Revisions { get; set; } = new();
}

public enum IqcRevisionKind { AMEND_FACT = 0, WITHDRAW_FACT = 1, AMEND_PROGRAM = 2, REOPEN = 3, APPEND_FACT = 4, REVIEW = 5 }

/// <summary>Append-only, versioned evidence. Original schedule/facts/reviews remain in their original tables.</summary>
public sealed class IqcSessionRevision
{
    public Guid Id { get; set; }
    public Guid SessionId { get; set; }
    public int Sequence { get; set; }
    public Guid? PreviousEntryId { get; set; }
    public IqcRevisionKind Kind { get; set; }
    public Guid? TargetFactId { get; set; }
    public int StateSchemaVersion { get; set; } = 1;
    public string StateJson { get; set; } = "";
    public string BeforeHash { get; set; } = "";
    public string IdentityHash { get; set; } = "";
    public string AfterHash { get; set; } = "";
    public string Reason { get; set; } = "";
    public string EvidenceReference { get; set; } = "";
    public DateTime RecordedAtUtc { get; set; }
    public Guid RecordedByUserId { get; set; }
    public string RecordedByName { get; set; } = "";
}

/// <summary>Append-only declared evidence. It does not control the cytometer or release patient results.</summary>
public sealed class IqcSessionFact
{
    public Guid Id { get; set; }
    public Guid SessionId { get; set; }
    public IqcSessionFactKind Kind { get; set; }
    public Guid? ControlId { get; set; }
    public DateTime OccurredAtLocal { get; set; }
    public DateTime? ValidUntilLocal { get; set; }
    public DateTime? EndAtLocal { get; set; }
    public IqcSessionOutcome? Outcome { get; set; }
    public string EvidenceReference { get; set; } = "";
    public string Notes { get; set; } = "";
    public DateTime RecordedAtUtc { get; set; }
    public Guid RecordedByUserId { get; set; }
    public string RecordedByName { get; set; } = "";
}
