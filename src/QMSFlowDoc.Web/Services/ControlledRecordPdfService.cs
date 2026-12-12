using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace QMSFlowDoc.Web.Services;

public sealed record ControlledRecordField(string Label, string? Value, bool KeepTogether = false);
public sealed record ControlledRecordSection(string Code, string Title, IReadOnlyList<ControlledRecordField> Fields);
public sealed record ControlledRecordGraphic(string Title, Action<XGraphics, XRect> Draw);
public sealed record ControlledRecordReport(string Laboratory, string Identifier, string Title, string Status,
    string TemplateVersion, string Revision, IReadOnlyList<ControlledRecordSection> Sections);

/// <summary>Plantilla común A4 con ajuste por ancho real y paginación sin pérdida de contenido.</summary>
public sealed class ControlledRecordPdfService
{
    public byte[] Create(ControlledRecordReport report, IReadOnlyList<ControlledRecordGraphic>? graphics = null)
    {
        var contentHash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(report)));
        using var writer = new Writer(report, contentHash);
        foreach (var section in report.Sections)
        {
            writer.Section(section);
            foreach (var field in section.Fields) writer.Field(field);
        }
        foreach (var graphic in graphics ?? Array.Empty<ControlledRecordGraphic>()) writer.Graphic(graphic);
        return writer.Finish();
    }

    private sealed class Writer : IDisposable
    {
        private const double Left = 42, Width = 511, Bottom = 757, LineHeight = 13;
        private readonly PdfDocument document = new();
        private readonly XFont body = new("Arial", 9);
        private readonly XFont heading = new("Arial", 10, XFontStyleEx.Bold);
        private readonly XFont small = new("Arial", 7.5);
        private readonly XFont title = new("Arial", 15, XFontStyleEx.Bold);
        private readonly ControlledRecordReport report;
        private readonly string contentHash;
        private readonly DateTime issuedAt = DateTime.UtcNow;
        private XGraphics? graphics;
        private string sectionTitle = string.Empty;
        private double y;

        public Writer(ControlledRecordReport report, string contentHash)
        {
            this.report = report; this.contentHash = contentHash;
        }

        private void NewPage()
        {
            graphics?.Dispose();
            var page = document.AddPage(); page.Size = PdfSharp.PageSize.A4;
            graphics = XGraphics.FromPdfPage(page);
            graphics.DrawString(report.Laboratory, heading, XBrushes.DarkBlue, Left, 32);
            var titleY = 54d;
            foreach (var line in Lines(report.Title, title))
            {
                graphics.DrawString(line, title, XBrushes.DarkBlue, Left, titleY); titleY += 19;
            }
            graphics.DrawString($"Expediente: {report.Identifier}", small, XBrushes.Black, Left, titleY + 1);
            graphics.DrawString($"Estado: {report.Status} | Modelo: {report.TemplateVersion} | Revisión: {report.Revision}", small, XBrushes.DimGray, Left, titleY + 14);
            graphics.DrawLine(new XPen(XColors.LightGray, .6), Left, titleY + 23, Left + Width, titleY + 23);
            y = titleY + 43;
            if (!string.IsNullOrEmpty(sectionTitle)) DrawSectionTitle();
        }

        public void Section(ControlledRecordSection section)
        {
            sectionTitle = $"{section.Code} - {section.Title}";
            NewPage();
        }

        public void Graphic(ControlledRecordGraphic graphic)
        {
            sectionTitle = graphic.Title;
            NewPage();
            graphic.Draw(graphics!, new XRect(Left, y, Width, Bottom - y));
        }

        private void DrawSectionTitle()
        {
            foreach (var line in Lines(sectionTitle, heading))
            {
                graphics!.DrawString(line, heading, XBrushes.DarkBlue, Left, y); y += 15;
            }
            y += 9;
        }

        private void Ensure(double height)
        {
            if (graphics is null || y + height > Bottom) NewPage();
        }

        public void Field(ControlledRecordField field)
        {
            // Short nominal rows should not be separated from their identifying label.
            // Long narratives may still flow across pages without losing content.
            if (field.KeepTogether)
            {
                if (graphics is null) NewPage();
                var height = Lines(field.Label, heading).Count() * 15 + Lines(field.Value ?? "No consta", body).Count() * LineHeight + 18;
                if (height <= 500) Ensure(height);
            }
            Ensure(45);
            foreach (var line in Lines(field.Label, heading))
            {
                Ensure(15); graphics!.DrawString(line, heading, XBrushes.DarkSlateGray, Left, y); y += 15;
            }
            foreach (var line in Lines(field.Value ?? "No consta", body))
            {
                Ensure(LineHeight); graphics!.DrawString(line, body, XBrushes.Black, Left, y); y += LineHeight;
            }
            y += 4;
            graphics!.DrawLine(new XPen(XColors.LightGray, .3), Left, y, Left + Width, y);
            y += 14;
        }

        // Respeta párrafos y parte códigos largos sin abreviar ni descartar datos.
        private IEnumerable<string> Lines(string value, XFont font)
        {
            foreach (var paragraph in value.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
            {
                if (paragraph.Length == 0) { yield return string.Empty; continue; }
                var remaining = paragraph;
                while (remaining.Length > 0)
                {
                    var length = 0;
                    var elements = StringInfo.GetTextElementEnumerator(remaining);
                    while (elements.MoveNext())
                    {
                        var candidateLength = elements.ElementIndex + elements.GetTextElement().Length;
                        if (length > 0 && graphics!.MeasureString(remaining[..candidateLength], font).Width > Width) break;
                        length = candidateLength;
                    }
                    if (length < remaining.Length)
                    {
                        var space = remaining.LastIndexOf(' ', Math.Max(0, length - 1), length);
                        if (space > 0) length = space + 1;
                    }
                    yield return remaining[..length].TrimEnd();
                    remaining = remaining[length..];
                }
            }
        }

        public byte[] Finish()
        {
            graphics?.Dispose(); graphics = null;
            for (var index = 0; index < document.Pages.Count; index++)
            {
                using var footer = XGraphics.FromPdfPage(document.Pages[index], XGraphicsPdfPageOptions.Append);
                footer.DrawLine(new XPen(XColors.LightGray, .6), Left, 775, Left + Width, 775);
                footer.DrawString($"Copia emitida {issuedAt:dd/MM/yyyy HH:mm} UTC | Página {index + 1} de {document.Pages.Count}", small, XBrushes.DimGray, Left, 789);
                footer.DrawString($"Huella del contenido: {contentHash}", small, XBrushes.DimGray, Left, 802);
                footer.DrawString("Contrastar con QMS. Esta copia no constituye una firma digital ni un certificado de conformidad ISO.", small, XBrushes.DimGray, Left, 815);
            }
            using var output = new MemoryStream(); document.Save(output, false); return output.ToArray();
        }

        public void Dispose() { graphics?.Dispose(); document.Dispose(); }
    }
}
