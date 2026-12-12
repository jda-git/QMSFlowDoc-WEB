using System.Globalization;
using System.Net;
using System.Text;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using QMSFlowDoc.Domain.Entities;

namespace QMSFlowDoc.Web.Services;

public sealed class CocktailPdfService
{
    public const double WidthMm = 55, HeightMm = 25;
    private const double Margin = 4.5, LineHeight = 7.3, FontSize = 6.2, BoldSize = 6.8;

    public byte[] Label(CocktailBatch batch, DateTime today)
    {
        using var document = new PdfDocument();
        document.Info.Title = "Etiqueta cóctel " + batch.LotNumber;
        var font = new XFont("Arial", FontSize);
        var bold = new XFont("Arial", BoldSize, XFontStyleEx.Bold);
        var number = 0;
        foreach (var lines in LabelPages(batch, today, font, bold))
        {
            var page = document.AddPage();
            page.Width = XUnit.FromMillimeter(WidthMm); page.Height = XUnit.FromMillimeter(HeightMm);
            var available = page.Width.Point - Margin * 2;
            using var graphics = XGraphics.FromPdfPage(page);
            var y = Margin;
            foreach (var line in lines)
            {
                graphics.DrawString(line.Text, line.Bold ? bold : font, XBrushes.Black,
                    new XRect(Margin, y, available, LineHeight), XStringFormats.TopLeft);
                y += LineHeight;
            }
            graphics.DrawString((++number).ToString(CultureInfo.InvariantCulture), font, XBrushes.Gray,
                new XRect(Margin, page.Height.Point - 7.5, available, 7), XStringFormats.TopRight);
        }
        using var output = new MemoryStream(); document.Save(output, false); return output.ToArray();
    }

    public string PrintLabel(CocktailBatch batch, DateTime today)
    {
        var html = new StringBuilder(FormattableString.Invariant($$"""
            <!doctype html><html lang="es"><head><meta charset="utf-8">
            <title>Etiqueta de cóctel</title>
            <style>
              @page { size: {{WidthMm}}mm {{HeightMm}}mm; margin: 0; }
              html, body { margin: 0; padding: 0; }
              .label { box-sizing: border-box; position: relative; width: {{WidthMm}}mm; height: {{HeightMm}}mm;
                       padding: {{Margin}}pt; break-inside: avoid; font: {{FontSize}}pt Arial, sans-serif; color: #000; }
              .label + .label { break-before: page; }
              .line { line-height: {{LineHeight}}pt; white-space: pre; }
              .bold { font-size: {{BoldSize}}pt; font-weight: bold; }
              .number { position: absolute; right: {{Margin}}pt; bottom: 1pt; color: #555; }
            </style></head><body>
            """));
        var number = 0;
        foreach (var lines in LabelPages(batch, today, new XFont("Arial", FontSize), new XFont("Arial", BoldSize, XFontStyleEx.Bold)))
        {
            html.Append("<section class=\"label\">");
            foreach (var line in lines)
                html.Append(line.Bold ? "<div class=\"line bold\">" : "<div class=\"line\">")
                    .Append(WebUtility.HtmlEncode(line.Text)).Append("</div>");
            html.Append("<span class=\"number\">").Append(++number).Append("</span></section>");
        }
        return html.Append("</body></html>").ToString();
    }

    private static List<List<(string Text, bool Bold)>> LabelPages(CocktailBatch batch, DateTime today, XFont font, XFont bold)
    {
        var definition = CocktailService.Definition(batch);
        var available = XUnit.FromMillimeter(WidthMm).Point - Margin * 2;
        var lines = new List<(string Text, bool Bold)>();
        // Layout uses measured glyph widths, not character-count truncation.
        using (var scratch = new PdfDocument())
        {
            var page = scratch.AddPage();
            using var g = XGraphics.FromPdfPage(page);
            Add(definition.Name, true);
            Add(batch.LotNumber, true);
            Add($"Prep. {batch.PreparedOn:dd/MM/yyyy} · Cad. {batch.ExpiresOn:dd/MM/yyyy}");
            Add($"{F(batch.DosePerTestUl)} µL/muestra · {batch.TheoreticalTests} det. teóricas");
            Add("Estado: " + Status(batch, today));
            Add("Incluye: " + string.Join("; ", batch.Components.Select(c => c.ReagentName
                + (string.IsNullOrWhiteSpace(c.Fluorescence) ? "" : " " + c.Fluorescence))));
            void Add(string text, bool isBold = false)
            {
                var current = "";
                foreach (var character in text.Replace("\r", " ").Replace("\n", " "))
                {
                    if (current.Length > 0 && g.MeasureString(current + character, isBold ? bold : font).Width > available)
                    {
                        lines.Add((current.TrimEnd(), isBold)); current = "";
                    }
                    current += character;
                }
                if (current.Length > 0) lines.Add((current.TrimEnd(), isBold));
            }
        }
        var capacity = (int)Math.Floor((XUnit.FromMillimeter(HeightMm).Point - Margin * 2 - 5) / LineHeight);
        var pages = new List<List<(string Text, bool Bold)>>();
        var index = 0;
        while (index < lines.Count)
        {
            var page = new List<(string Text, bool Bold)>();
            if (pages.Count > 0) page.Add((batch.LotNumber + " (cont.)", false));
            while (index < lines.Count && page.Count < capacity) page.Add(lines[index++]);
            pages.Add(page);
        }
        return pages;
    }

    public byte[] Record(CocktailBatch batch, string laboratory, DateTime today)
    {
        var recipe = CocktailService.Definition(batch);
        return new ControlledRecordPdfService().Create(new(laboratory, batch.LotNumber, "Preparación y seguimiento de cóctel",
            Status(batch, today), "1.0", batch.Id.ToString("N"),
            [
                new("Identificación", "Receta y preparación",
                [
                    new("Receta", $"{batch.RecipeCode} / v{batch.RecipeVersion} - {recipe.Name}"),
                    new("Preparación y caducidad", $"Preparación declarada: {batch.PreparedOn:dd/MM/yyyy}\nRegistro UTC: {batch.RecordedUtc:O}\nCaducidad manual: {batch.ExpiresOn:dd/MM/yyyy}\nPreparó: {batch.PreparedByName}; cuenta {batch.PreparedByUserId}"),
                    new("Volúmenes", $"{F(batch.DosePerTestUl)} µL por determinación\nSolicitadas: {batch.RequestedTests}; exceso de preparación: {F(batch.ExcessPercent)} %\nVolumen preparado: {F(batch.TotalVolumeUl)} µL; determinaciones teóricas: {batch.TheoreticalTests}\nVolumen teórico restante: {F(batch.RemainingVolumeUl)} µL"),
                    new("Ubicación y conservación", batch.Location + "\n" + recipe.StorageConditions),
                    new("Avisos actuales", string.IsNullOrWhiteSpace(batch.CurrentWarning) ? "Sin avisos de fuente detectados en esta consulta; no sustituye el QC." : batch.CurrentWarning),
                    new("Preparación comprobada", batch.PreparationNotes),
                    new("Instrucciones de receta", recipe.PreparationInstructions),
                    new("Titulación, estabilidad y evidencia", recipe.StabilityAndTitrationReference + "\n" + recipe.EvidenceSnapshot),
                    new("Criterios QC", recipe.QualityCriteria)
                ]),
                new("Componentes", "Lotes y volúmenes exactos",
                    batch.Components.Select(c => new ControlledRecordField(c.ReagentName + " · " + c.Fluorescence,
                        $"Clon: {c.Clone}\nLote fuente: {c.SourceLotNumber}; identificador {c.ReagentLotId}\nVolumen añadido: {F(c.VolumeUl)} µL\nCaducidad fabricante: {c.SourceExpiryOn:dd/MM/yyyy}; apertura: {c.SourceOpenedOn:dd/MM/yyyy}; límite efectivo: {c.EffectiveExpiryOn:dd/MM/yyyy}")).ToList()),
                new("Actuaciones", "QC, liberación y uso",
                    batch.Events.OrderBy(e => e.RecordedUtc).ThenBy(e => e.Id).Select(e => new ControlledRecordField(e.Kind,
                        $"{e.UserName}; cuenta {e.UserId}; UTC {e.RecordedUtc:O}\n{e.Notes}\nVolumen: {F(e.VolumeUl)} µL\n{e.EvidenceSnapshot}")).ToList()),
                new("Límites", "Interpretación",
                [
                    new("Trazabilidad", "El stock de los reactivos fuente se cuenta en viales: no se restan µL de ese contador. Las determinaciones restantes son teóricas, sin corregir evaporación, volumen muerto o pérdidas no declaradas. Preparación y etiqueta no sustituyen validación de estabilidad, titulación ni QC. No introducir identificadores de pacientes."),
                    new("Etiqueta", "55 x 25 mm, imprimir al 100 %, sin ajustar a página. Si hay continuación, conservar todas las etiquetas del mismo lote. El estado impreso corresponde a la emisión; comprobar siempre el estado actual en QMS.")
                ])
            ]));
    }

    public static string Status(CocktailBatch batch, DateTime today) => batch.Status == CocktailBatchStatus.VOID ? "Anulado"
        : batch.ExpiresOn.Date < today.Date ? "Caducado - no usar"
        : !string.IsNullOrWhiteSpace(batch.CurrentWarning) ? "Revisar fuente - no usar"
        : batch.Status switch
        {
            CocktailBatchStatus.PENDING_QC => "Pendiente QC - no usar",
            CocktailBatchStatus.RELEASED => "Liberado",
            CocktailBatchStatus.BLOCKED => "Bloqueado - no usar",
            CocktailBatchStatus.CONSUMED => "Agotado",
            _ => "No habilitado"
        };
    private static string F(decimal value) => value.ToString("0.###", CultureInfo.GetCultureInfo("es-ES"));
}
