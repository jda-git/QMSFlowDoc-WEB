using PdfSharp.Drawing;
using PdfSharp.Pdf;
using QMSFlowDoc.Domain.Entities;

namespace QMSFlowDoc.Web.Services;

public sealed class ControlledCopyPdfService
{
    private const string Code = "REG-CIT-GEN-006-02 / copias";
    public byte[] Record(ControlledCopy c, string laboratory, string? warning = null)
    {
        var sections = new List<ControlledRecordSection> { Definition(c, "Ficha de seguimiento, NO es copia operativa") };
        if (warning != null) sections.Add(new(Code, "Advertencia actual", new[] { new ControlledRecordField("Vigencia", warning) }));
        if (c.Reviews.Any()) sections.Add(new(Code, "Revisiones conservadas", c.Reviews.OrderBy(r => r.RecordedAt).Select(r =>
        {
            var p = ControlledCopyService.Review(r);
            return new ControlledRecordField($"{p.OnDate:dd/MM/yyyy} · {r.RecordedByName} · {(r.Accepted ? "Conforme" : "No conforme / retirada requerida")}",
                $"Registrada {r.RecordedAt:dd/MM/yyyy HH:mm} UTC\n{p.Conclusion}\nPróxima revisión propuesta: {p.NextReviewOn:dd/MM/yyyy}\n{r.SourceStateSnapshot}\n" +
                string.Join("\n", p.Checks.Select(k => $"{ControlledCopyService.Check(k.Kind)}: {(k.Passed ? "Sí" : "No")}. {k.Notes}")));
        }).ToArray()));
        return new ControlledRecordPdfService().Create(new(laboratory, c.CopyNumber, "Seguimiento de copia impresa", ControlledCopyService.Status(c.Status), "1.0", c.RevisionToken.ToString("N"), sections));
    }
    public byte[] List(IReadOnlyList<ControlledCopy> copies, string laboratory, string filter, IReadOnlyDictionary<Guid, string> warnings) => new ControlledRecordPdfService().Create(new(laboratory, "Índice de copias", "Listado de copias impresas", "Consulta de seguimiento, no copia operativa", "1.0", DateTime.UtcNow.ToString("yyyyMMddHHmmss"), new[] {
        new ControlledRecordSection(Code, "Listado filtrado", new[] { new ControlledRecordField("Filtro", filter) }.Concat(copies.Select(c => {
            var p = ControlledCopyService.Request(c); return new ControlledRecordField(c.CopyNumber, $"{c.SourceSnapshot}\n{ControlledCopyService.Status(c.Status)}\n{warnings.GetValueOrDefault(c.Id)}\nUbicación: {p.Location}; custodio: {c.CustodianName}; próxima revisión {c.NextReviewOn:dd/MM/yyyy}");
        })).ToArray()) }));
    public byte[] OperationalCopy(ControlledCopy c, byte[] source, string laboratory)
    {
        using (var inspectionStream = new MemoryStream(source))
        using (var inspection = PdfSharp.Pdf.IO.PdfReader.Open(inspectionStream, PdfSharp.Pdf.IO.PdfDocumentOpenMode.Import))
        {
            // XPdfForm reproduces page content, not interactive fields or annotations.
            // Refuse them rather than silently omitting approved values, signatures or notes.
            if (inspection.Internals.Catalog.Elements.ContainsKey("/AcroForm") || inspection.Pages.Cast<PdfPage>().Any(p =>
                p.Annotations.Cast<PdfSharp.Pdf.Annotations.PdfAnnotation>().Any(a => a.Elements.GetName("/Subtype") != "/Link")))
                throw new ControlledRecordValidationException("El PDF contiene formularios, firmas o anotaciones que esta reproducción no puede conservar. Use una reproducción estática aprobada y verificada en el Gestor; conserve el original firmado, sin modificarlo.");
        }
        var cover = new ControlledRecordPdfService().Create(new(laboratory, c.CopyNumber, "COPIA CONTROLADA", "Emitida; activar solo tras impresión y ubicación confirmadas", "1.0", c.RevisionToken.ToString("N"), new[] { Definition(c, "Carátula inseparable del documento completo", true) }));
        using var output = new PdfDocument(); using var coverStream = new MemoryStream(cover); using var coverDoc = PdfSharp.Pdf.IO.PdfReader.Open(coverStream, PdfSharp.Pdf.IO.PdfDocumentOpenMode.Import);
        foreach (var page in coverDoc.Pages) output.AddPage(page);
        using var sourceStream = new MemoryStream(source); using var form = XPdfForm.FromStream(sourceStream);
        if (form.PageCount < 1) throw new ControlledRecordValidationException("El PDF de origen no contiene páginas.");
        for (var i = 1; i <= form.PageCount; i++)
        {
            form.PageNumber = i; var page = output.AddPage(); page.Size = PdfSharp.PageSize.A4; if (form.PointWidth > form.PointHeight) page.Orientation = PdfSharp.PageOrientation.Landscape;
            using var g = XGraphics.FromPdfPage(page); var width = page.Width.Point; var height = page.Height.Point;
            // A dedicated outer margin preserves every source mark without drawing over its text.
            var scale = Math.Min((width - 36) / form.PointWidth, (height - 68) / form.PointHeight);
            g.DrawImage(form, (width - form.PointWidth * scale) / 2, 24, form.PointWidth * scale, form.PointHeight * scale);
            var font = new XFont("Arial", 8, XFontStyleEx.Bold);
            g.DrawString("COPIA CONTROLADA · " + c.CopyNumber, font, XBrushes.DarkBlue, 18, 15);
            g.DrawString($"Documento adjunto {i}/{form.PageCount} · PDF emitido {c.GeneratedAt:dd/MM/yyyy HH:mm} UTC", font, XBrushes.DarkBlue, 18, height - 27);
            g.DrawString("Solo en ubicación autorizada; carátula inseparable. No fotocopiar ni redistribuir. Verificar vigencia en QMS.", new XFont("Arial", 7), XBrushes.Black, 18, height - 14);
        }
        for (var index = 0; index < output.Pages.Count; index++)
        {
            var page = output.Pages[index]; using var g = XGraphics.FromPdfPage(page, XGraphicsPdfPageOptions.Append);
            g.DrawString($"Ejemplar · hoja global {index + 1} de {output.Pages.Count}", new XFont("Arial", 7), XBrushes.DarkBlue,
                new XRect(page.Width.Point - 210, 9, 192, 12), XStringFormats.TopRight);
        }
        using var result = new MemoryStream(); output.Save(result, false); return result.ToArray();
    }
    private static ControlledRecordSection Definition(ControlledCopy c, string purpose, bool operational = false)
    {
        var p = ControlledCopyService.Request(c);
        return new(Code, purpose, new ControlledRecordField[] {
            new("Identidad de la fuente autorizada", c.SourceSnapshot),
            new("Copia, ubicación y custodia", $"Número: {c.CopyNumber}\nUbicación exclusiva: {p.Location}\nCustodio: {c.CustodianName}; usuario ID {c.CustodianUserId}\nDuración: {(p.ValidUntil.HasValue ? "hasta " + p.ValidUntil.Value.ToString("dd/MM/yyyy") : "sin fecha final; sujeta a vigencia y revisión")}\nPróxima revisión: {c.NextReviewOn:dd/MM/yyyy}"),
            new("Solicitud y retirada prevista", $"{c.RequestedByName}; {c.RequestedAt:dd/MM/yyyy HH:mm} UTC\nNecesidad: {p.Reason}\nMecanismo de retirada: {p.WithdrawalProcedure}"),
            new("Autorización", $"{c.AuthorisedByName ?? "Pendiente"}; {Utc(c.AuthorisedAt)}\n{c.AuthorisationNotes}"),
            new("Emisión y puesta en uso", $"Generación de PDF: {c.GeneratedByName ?? "Pendiente"}; {Utc(c.GeneratedAt)}\nFecha real de impresión: {(operational ? "____/____/________ (cumplimentar al imprimir y confirmar en QMS)" : c.PrintedOn?.ToString("dd/MM/yyyy") ?? "Pendiente")}\nUbicación confirmada por: {c.PlacedByName ?? "Pendiente"}; {Utc(c.PlacedAt)}\n{c.PlacementNotes}"),
            new("Decisión final y evidencia de retirada", $"{c.EndedByName ?? "No consta"}; {Utc(c.EndedAt)}\n{c.EndReason}\n{c.WithdrawalEvidenceSnapshot}"),
            new("Condiciones de uso", "La generación no acredita que se haya impreso o colocado. Confirmar esa actuación en QMS antes de usar. La copia queda invalidada si cambia la fuente/versión/aprobación, vence su duración o revisión, o una revisión resulta no conforme. Retirar físicamente y registrar evidencia; QMS no recoge ni destruye papel. No fotocopiar, escanear, trasladar o redistribuir sin nueva autorización. Una descarga ordinaria sigue siendo NO CONTROLADA.") });
    }
    private static string Utc(DateTime? date) => date?.ToString("dd/MM/yyyy HH:mm 'UTC'") ?? "No consta";
}
