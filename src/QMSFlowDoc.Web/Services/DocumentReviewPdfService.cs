using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.Domain.Entities;

namespace QMSFlowDoc.Web.Services;

public sealed class DocumentReviewPdfService
{
    private const string Code = "REG-CIT-GEN-006-02";
    public byte[] Record(DocumentReviewRecord r, string lab)
    {
        var sections = new List<ControlledRecordSection> {
            new(Code, "Identificación y decisiones", new ControlledRecordField[] {
                new("Finalidad y fuente fijada", DocumentReviewService.Kind(r.Kind) + "\n" + r.SourceSnapshot),
                new("Autoría y modelo", $"{r.RecordNumber}; modelo 1.0\n{r.CreatedByName}; {Utc(r.CreatedAt)}\nPróxima revisión anterior: {r.PreviousReviewDue?.ToString("dd/MM/yyyy") ?? "No constaba"}"),
                new("Revisión técnica", $"{r.TechnicalReviewerName ?? "Pendiente"}; {Utc(r.TechnicalReviewedAt)}"),
                new("Revisión de calidad", $"{r.QualityReviewerName ?? "Pendiente"}; {Utc(r.QualityReviewedAt)}"),
                new("Decisión final", $"{DocumentReviewService.Status(r.Status)}\n{r.CompletedByName ?? "Pendiente"}; {Utc(r.CompletedAt)}\n{r.CompletionNotes}"),
                new("Huella de identificación de fuente", r.SourceFingerprint),
                new("Alcance", "No modifica el archivo del documento. En revisión sin cambios no genera una versión ni reescribe la aprobación original. Las evidencias se recuperan en sus repositorios autorizados. Contraseña y huellas no son firma digital cualificada ni declaración de conformidad ISO.") }),
            FormSection(DocumentReviewPolicy.Form(r), "Contenido y checklist de revisión actual") };
        if (r.Actions.Any()) sections.Add(new(Code, "Historial de decisiones y cambios", r.Actions.OrderBy(a => a.At).Select(a => new ControlledRecordField(a.Action,
            $"{a.UserName}; {Utc(a.At)}\n{a.Notes}\nHuella del formulario conservado: {Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(a.FormSnapshot)))}")).ToArray()));
        foreach (var old in r.Actions.Where(a => a.FormSnapshot != r.FormJson).GroupBy(a => a.FormSnapshot))
        {
            var first = old.OrderBy(a => a.At).First();
            sections.Add(FormSection(DocumentReviewPolicy.Form(new() { FormJson = first.FormSnapshot }), $"Formulario histórico conservado desde {Utc(first.At)}; {first.UserName}"));
        }
        return new ControlledRecordPdfService().Create(new(lab, r.RecordNumber, "Control previo y revisión documental", DocumentReviewService.Status(r.Status), "1.0", r.RevisionToken.ToString("N"), sections));
    }
    public byte[] List(IReadOnlyList<DocumentReviewRecord> records, string lab, string filter) => new ControlledRecordPdfService().Create(new(lab, "Índice de revisión documental", "Revisiones documentales", "Listado de seguimiento", "1.0", DateTime.UtcNow.ToString("yyyyMMddHHmmss"), new[] {
        new ControlledRecordSection(Code, "Listado filtrado", new[] { new ControlledRecordField("Filtro", filter) }.Concat(records.Select(r => new ControlledRecordField(r.RecordNumber,
            $"{DocumentReviewService.Kind(r.Kind)}; {DocumentReviewService.Status(r.Status)}\n{r.SourceSnapshot.Split('\n')[0]}\nTécnica: {r.TechnicalReviewerName ?? "Pendiente"}; Calidad: {r.QualityReviewerName ?? "Pendiente"}\nPróxima revisión propuesta: {DocumentReviewPolicy.Form(r).NextReviewOn:dd/MM/yyyy}; decisión: {r.CompletedByName ?? "Pendiente"}; {Utc(r.CompletedAt)}"))).ToArray()) }));
    private static ControlledRecordSection FormSection(DocumentReviewForm p, string title)
    {
        var fields = new List<ControlledRecordField> {
            new("Actividad y periodicidad", $"Tipo de cambio (si aplica a versión): {p.ChangeKind}\nFecha real de revisión: {p.ActivityOn:dd/MM/yyyy}; próxima revisión propuesta: {p.NextReviewOn:dd/MM/yyyy}"),
            new("Motivo", p.Reason), new("Objeto, alcance y práctica real", p.PracticeAndScope), new("Responsabilidades", p.Responsibilities), new("Registros y repositorios", p.RecordsAndRepositories),
            new("Referencias y fuentes comprobadas", p.ReferencesAndSources), new("Evaluación de impacto", p.ImpactAssessment),
            new("Lectura y formación", $"Evidencia adicional requerida: {(p.TrainingRequired ? "Sí" : "No")}\nLectura nominal previa planificada para publicación diferida: {(p.NominalReadingPlanned ? "Sí, bloquea publicación" : "No")}\n{p.TrainingAssessmentAndAudience}\n{Reference(p.TrainingEvidence)}"),
            new("Revisión especializada", $"Requerida: {(p.SpecialistReviewRequired ? "Sí" : "No")}\n{Reference(p.SpecialistEvidence)}"),
            new("Comunicación, índice, entrada en vigor y retirada", p.PublicationAndWithdrawalReadiness), new("Conclusión", p.Conclusion) };
        fields.AddRange(p.Checks.Select(k => new ControlledRecordField(DocumentReviewService.Check(k.Kind), DocumentReviewService.Outcome(k.Outcome) + "\n" + k.Notes)));
        return new(Code, title, fields);
    }
    private static string Reference(RestrictedEvidenceReference? e) => e == null || string.IsNullOrWhiteSpace(e.Code) ? "No consta referencia / no requerida si está justificado" : $"{e.Code}; edición {e.Version}; custodia {e.RepositoryReference}; responsable {e.ApprovedBy}; {e.ApprovedOn:dd/MM/yyyy}; SHA-256 {e.Sha256}\nMetadatos declarados; QMS no accede al archivo externo ni verifica su firma.";
    private static string Utc(DateTime? date) => date?.ToString("dd/MM/yyyy HH:mm 'UTC'") ?? "No consta";
}
