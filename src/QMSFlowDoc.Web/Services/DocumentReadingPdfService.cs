using QMSFlowDoc.Domain.Entities;

namespace QMSFlowDoc.Web.Services;

public sealed class DocumentReadingPdfService
{
    private const string Code = "Personal y formación - evidencia de lectura documental";
    public byte[] Record(DocumentReadingView item, string laboratory)
    {
        var r = item.Record;
        return new ControlledRecordPdfService().Create(new(laboratory, r.RecordNumber, "Constancia nominal de lectura documental", DocumentReadingService.Status(r.Status), "1.0", r.RevisionToken.ToString("N"), new[] {
            new ControlledRecordSection(Code, "Identificación y constancia", new ControlledRecordField[] {
                new("Documento y versión exacta", r.SourceLabel), new("Destinatario y puesto al asignar", r.ReaderName + "\n" + r.ReaderPosition + "\nCuenta: " + r.ReaderUserId),
                new("Finalidad de lectura", r.PreparationPublicationId.HasValue ? "Lectura PREVIA de versión candidata aprobada, NO VIGENTE al asignar; expediente " + r.PreparationPublicationId + ". No habilita el uso operativo. La entrada en vigor real se consulta en el Gestor, no en esta constancia histórica." : "Lectura de versión vigente al asignar"),
                new("Asignación y plazo", $"{r.AssignedByName}; {Utc(r.AssignedAt)}\nPlazo: {r.DueOn:dd/MM/yyyy} (fecha local)"), new("Motivo, alcance e instrucciones", r.Instructions),
                new("Confirmación personal", r.AcknowledgedAt.HasValue ? $"{r.ReaderName}; {Utc(r.AcknowledgedAt)}\n{r.Acknowledgement}" : "No consta confirmación personal"),
                new("Estado de seguimiento al emitir", FollowUp(item)), new("Identificación técnica de la fuente fijada", SourceDescription(r)), new("Huella de identificación de fuente", r.SourceFingerprint),
                new("Alcance y confidencialidad", "Evidencia electrónica nominal del expediente de Personal, sin crear una hoja GEN adicional. La confirmación usa contraseña del destinatario, no de su responsable. No demuestra por sí sola lectura efectiva, competencia, formación práctica ni autorización técnica. No es firma digital cualificada. No transfiere confirmaciones a otra versión ni modifica aprobación o vigencia documental. Modelo pendiente de validación por el laboratorio.") }),
            new ControlledRecordSection(Code, "Historial de actuaciones conservadas", r.Actions.OrderBy(a => a.At).Select(a => new ControlledRecordField(a.Action, $"{a.UserName}; {Utc(a.At)}\n{a.Notes}")).ToArray()) }));
    }
    public byte[] List(IReadOnlyList<DocumentReadingView> items, string laboratory, string filter) => new ControlledRecordPdfService().Create(new(laboratory, "Seguimiento de lecturas", "Lecturas documentales nominales", "Listado filtrado", "1.0", DateTime.UtcNow.ToString("yyyyMMddHHmmss"), new[] {
        new ControlledRecordSection(Code, "Seguimiento nominal", new[] { new ControlledRecordField("Alcance y filtros", filter + "\nSolo personas/asignaciones visibles para quien emite. No mide cobertura total de formación ni competencia. Documento nominal: custodiar con acceso restringido.") }.Concat(items.Select(i => new ControlledRecordField(i.Record.RecordNumber, $"{i.Record.SourceLabel}\n{i.Record.ReaderName}; {i.Record.ReaderPosition}\n{DocumentReadingService.Status(i.Record.Status)}; plazo {i.Record.DueOn:dd/MM/yyyy}\n{FollowUp(i)}\nConfirmación: {Utc(i.Record.AcknowledgedAt)}", KeepTogether: true))).ToArray()) }));
    private static string SourceDescription(DocumentReadingAssignment r)
    {
        using var json = System.Text.Json.JsonDocument.Parse(r.SourceSnapshot); var s = json.RootElement;
        string Value(string name) => s.TryGetProperty(name, out var value) ? value.ToString() : "No consta";
        return $"Versión: {Value("VersionId")}\nArchivo: {Value("FileName")}\nSHA-256 del archivo: {Value("Sha256")}\nAprobador (cuenta): {Value("ApprovedByUserId")}\nAprobación UTC: {Value("ApprovalDate")}\nEntrada en vigor UTC: {Value("EffectiveFrom")}";
    }
    public static string FollowUp(DocumentReadingView i) => (i.SourceWarning ?? (i.Record.PreparationPublicationId.HasValue ? "Preparación verificada; NO VIGENTE al asignar" : "Identificación y vigencia documental comprobadas")) + (i.ReaderActive ? "" : "\nDestinatario/perfil ya no activo o vinculado") + (i.Record.Status is DocumentReadingStatus.PENDING or DocumentReadingStatus.CLARIFICATION && i.Record.DueOn.Date < DateTime.Today ? "\nPlazo de lectura vencido" : "");
    private static string Utc(DateTime? value) => value?.ToString("dd/MM/yyyy HH:mm 'UTC'") ?? "No consta";
}
