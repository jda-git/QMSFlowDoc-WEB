namespace QMSFlowDoc.Domain.Entities;

/// <summary>Immutable safe aggregate receipt. Never stores uploaded documents, source rows or access contexts.</summary>
public sealed class MiniLisPackageReceipt
{
    public Guid Id { get; set; }
    public DateTime From { get; set; }
    public DateTime To { get; set; }
    public DateTime SourceGeneratedUtc { get; set; }
    public string ParserVersion { get; set; } = "";
    public string PackageFingerprint { get; set; } = "";
    public string PackageJson { get; set; } = "{}";
    public string Reason { get; set; } = "";
    public DateTime RecordedUtc { get; set; }
    public Guid RecordedByUserId { get; set; }
    public string RecordedByName { get; set; } = "";
}
