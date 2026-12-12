using PdfSharp.Drawing;
using QMSFlowDoc.Application.Services.Environmental;
using QMSFlowDoc.Domain.Entities;

namespace QMSFlowDoc.Web.Services;

public sealed class EnvironmentalPdfReportService
{
    private static readonly XFont Heading = new("Arial", 10, XFontStyleEx.Bold);
    private static readonly XFont Axis = new("Arial", 6.5);

    // Charts share the common report header, footer, identity and pagination.
    public byte[] CreateControlled(ControlledRecordReport document, EnvironmentalMonthlyReport report, EnvironmentalRanges ranges)
    {
        var start = report.PeriodStart.Date;
        var end = report.PeriodEnd.Date == DateTime.MaxValue.Date ? DateTime.MaxValue : report.PeriodEnd.Date.AddDays(1);
        var graphics = new List<ControlledRecordGraphic>();
        void Single(EnvironmentalSource source, string title, XColor color, decimal min, decimal max)
        {
            var readings = report.Readings.Where(r => r.Source == source).OrderBy(r => r.RecordedAt).ToList();
            if (!readings.Any(r => !r.SensorNotConnected && r.TemperatureCelsius.HasValue)) return;
            graphics.Add(new(title, (g, rect) => DrawSingleTrend(g, readings, rect.X, rect.Y + 14, rect.Width - 4, 325, "", "°C", color, min, max, start, end)));
        }
        Single(EnvironmentalSource.REFRIGERATOR, "Temperatura de nevera", XColors.RoyalBlue, ranges.RefrigeratorMin, ranges.RefrigeratorMax);
        Single(EnvironmentalSource.FREEZER, "Temperatura de congelador", XColors.MediumPurple, ranges.FreezerMin, ranges.FreezerMax);
        var room = report.Readings.Where(r => r.Source == EnvironmentalSource.ROOM).OrderBy(r => r.RecordedAt).ToList();
        if (room.Any(r => !r.SensorNotConnected && (r.TemperatureCelsius.HasValue || r.HumidityPercent.HasValue)))
            graphics.Add(new("Temperatura y humedad ambiental", (g, rect) => DrawCombinedTrend(g, room, room, rect.X, rect.Y + 14, rect.Width - 4, 325, "", "°C", "%", XColors.DarkOrange, XColors.DeepSkyBlue, ranges.RoomTemperatureMin, ranges.RoomTemperatureMax, ranges.RoomHumidityMin, ranges.RoomHumidityMax, start, end)));
        return new ControlledRecordPdfService().Create(document, graphics);
    }

    private static void DrawSingleTrend(XGraphics graphics, IReadOnlyList<EnvironmentalReading> readings, double x, double y, double width, double height, string title, string unit, XColor color, decimal minimumLimit, decimal maximumLimit, DateTime? periodStart = null, DateTime? periodEnd = null)
    {
        if (!string.IsNullOrEmpty(title)) graphics.DrawString(title, Heading, XBrushes.Black, x, y); y += 12;
        var plot = new XRect(x + 42, y, width - 52, height - 30);
        var values = readings.Where(r => !r.SensorNotConnected && r.TemperatureCelsius.HasValue).Select(r => r.TemperatureCelsius!.Value).ToList();
        var range = Range(values, minimumLimit, maximumLimit); DrawGridAndAxes(graphics, plot, range, unit, null, null);
        DrawLimit(graphics, plot, minimumLimit, range, XColors.ForestGreen, $"Mín. {minimumLimit:N1} {unit}");
        DrawLimit(graphics, plot, maximumLimit, range, XColors.IndianRed, $"Máx. {maximumLimit:N1} {unit}");
        DrawSeries(graphics, readings, r => r.TemperatureCelsius, plot, range, color, periodStart, periodEnd);
        DrawDateAxis(graphics, readings, plot, periodStart, periodEnd);
    }

    private static void DrawCombinedTrend(XGraphics graphics, IReadOnlyList<EnvironmentalReading> temperatures, IReadOnlyList<EnvironmentalReading> humidity, double x, double y, double width, double height, string title, string leftUnit, string rightUnit, XColor temperatureColor, XColor humidityColor, decimal temperatureMinimum, decimal temperatureMaximum, decimal humidityMinimum, decimal humidityMaximum, DateTime? periodStart = null, DateTime? periodEnd = null)
    {
        if (!string.IsNullOrEmpty(title)) graphics.DrawString(title, Heading, XBrushes.Black, x, y); y += 12;
        var plot = new XRect(x + 42, y, width - 94, height - 30);
        var temperatureRange = Range(temperatures.Where(r => !r.SensorNotConnected && r.TemperatureCelsius.HasValue).Select(r => r.TemperatureCelsius!.Value), temperatureMinimum, temperatureMaximum); var humidityRange = Range(humidity.Where(r => !r.SensorNotConnected && r.HumidityPercent.HasValue).Select(r => r.HumidityPercent!.Value), humidityMinimum, humidityMaximum);
        DrawGridAndAxes(graphics, plot, temperatureRange, leftUnit, humidityRange, rightUnit);
        DrawLimit(graphics, plot, temperatureMinimum, temperatureRange, XColors.DarkOrange, $"Temp. mín. {temperatureMinimum:N1} °C");
        DrawLimit(graphics, plot, temperatureMaximum, temperatureRange, XColors.IndianRed, $"Temp. máx. {temperatureMaximum:N1} °C");
        DrawRightLimit(graphics, plot, humidityMinimum, humidityRange, XColors.DeepSkyBlue, $"H. mín. {humidityMinimum:N0} %");
        DrawRightLimit(graphics, plot, humidityMaximum, humidityRange, XColors.RoyalBlue, $"H. máx. {humidityMaximum:N0} %");
        DrawSeries(graphics, temperatures, r => r.TemperatureCelsius, plot, temperatureRange, temperatureColor, periodStart, periodEnd);
        DrawSeries(graphics, humidity, r => r.HumidityPercent, plot, humidityRange, humidityColor, periodStart, periodEnd);
        DrawDateAxis(graphics, temperatures.Concat(humidity).OrderBy(r => r.RecordedAt).ToList(), plot, periodStart, periodEnd);
        graphics.DrawRectangle(new XSolidBrush(temperatureColor), x + 45, plot.Bottom + 35, 7, 7); graphics.DrawString("Temperatura (°C), eje izquierdo", Axis, XBrushes.Black, x + 55, plot.Bottom + 42);
        graphics.DrawRectangle(new XSolidBrush(humidityColor), x + 240, plot.Bottom + 35, 7, 7); graphics.DrawString("Humedad (%), eje derecho", Axis, XBrushes.Black, x + 250, plot.Bottom + 42);
    }

    private static void DrawGridAndAxes(XGraphics graphics, XRect plot, (decimal Min, decimal Max) leftRange, string leftUnit, (decimal Min, decimal Max)? rightRange, string? rightUnit)
    {
        for (var index = 0; index < 5; index++)
        {
            var ratio = index / 4d; var yy = plot.Y + plot.Height * ratio; graphics.DrawLine(new XPen(XColors.LightGray, .35), plot.X, yy, plot.Right, yy);
            var left = leftRange.Max - (leftRange.Max - leftRange.Min) * (decimal)ratio; graphics.DrawString($"{left:N1} {leftUnit}", Axis, XBrushes.DimGray, new XRect(plot.X - 39, yy - 4, 36, 9), XStringFormats.TopRight);
            if (rightRange.HasValue) { var right = rightRange.Value.Max - (rightRange.Value.Max - rightRange.Value.Min) * (decimal)ratio; graphics.DrawString($"{right:N0} {rightUnit}", Axis, XBrushes.DimGray, new XRect(plot.Right + 3, yy - 4, 38, 9), XStringFormats.TopLeft); }
        }
        graphics.DrawLine(XPens.Gray, plot.X, plot.Y, plot.X, plot.Bottom); graphics.DrawLine(XPens.Gray, plot.X, plot.Bottom, plot.Right, plot.Bottom);
    }

    private static void DrawLimit(XGraphics graphics, XRect plot, decimal value, (decimal Min, decimal Max) range, XColor color, string label)
    {
        var y = plot.Bottom - (double)((value - range.Min) / (range.Max - range.Min)) * plot.Height;
        var pen = new XPen(color, .8) { DashStyle = XDashStyle.Dash };
        graphics.DrawLine(pen, plot.X, y, plot.Right, y);
        graphics.DrawString(label, Axis, new XSolidBrush(color), plot.X + 3, Math.Max(plot.Y + 8, y - 2));
    }

    private static void DrawRightLimit(XGraphics graphics, XRect plot, decimal value, (decimal Min, decimal Max) range, XColor color, string label)
    {
        var y = plot.Bottom - (double)((value - range.Min) / (range.Max - range.Min)) * plot.Height;
        var pen = new XPen(color, .8) { DashStyle = XDashStyle.DashDot };
        graphics.DrawLine(pen, plot.X, y, plot.Right, y);
        graphics.DrawString(label, Axis, new XSolidBrush(color), plot.Right - 3, Math.Max(plot.Y + 8, y - 2), XStringFormats.BottomRight);
    }

    private static void DrawSeries(XGraphics graphics, IReadOnlyList<EnvironmentalReading> readings, Func<EnvironmentalReading, decimal?> selector, XRect plot, (decimal Min, decimal Max) range, XColor color, DateTime? periodStart = null, DateTime? periodEnd = null)
    {
        if (readings.Count == 0) return;
        var start = periodStart ?? readings.First().RecordedAt; var end = periodEnd ?? readings.Last().RecordedAt; var seconds = Math.Max(1, (end - start).TotalSeconds); var pen = new XPen(color, 1.05);
        XPoint? previous = null;
        foreach (var reading in readings)
        {
            var value = selector(reading);
            if (reading.SensorNotConnected || !value.HasValue) { previous = null; continue; }
            var point = new XPoint(plot.X + (reading.RecordedAt - start).TotalSeconds / seconds * plot.Width, plot.Bottom - (double)((value.Value - range.Min) / (range.Max - range.Min)) * plot.Height);
            if (previous.HasValue) graphics.DrawLine(pen, previous.Value, point);
            graphics.DrawEllipse(new XSolidBrush(color), point.X - 1, point.Y - 1, 2, 2); previous = point;
        }
    }

    private static void DrawDateAxis(XGraphics graphics, IReadOnlyList<EnvironmentalReading> readings, XRect plot, DateTime? periodStart = null, DateTime? periodEnd = null)
    {
        if (readings.Count == 0) return;
        var origin = periodStart ?? readings.First().RecordedAt;
        var start = origin.Date; var end = periodEnd?.AddTicks(-1).Date ?? readings.Last().RecordedAt.Date; var totalDays = Math.Max(0, (end - start).Days); var span = Math.Max(1, ((periodEnd ?? readings.Last().RecordedAt) - origin).TotalSeconds);
        // Imported batches are normally monthly. Bound ticks for malformed or
        // exceptionally long periods without discarding any measured points.
        var step = Math.Max(1, (int)Math.Ceiling(totalDays / 93d));
        for (var day = 0; day <= totalDays; day += step)
        {
            var date = start.AddDays(day);
            var relative = Math.Clamp((date - origin).TotalSeconds / span, 0d, 1d); var xx = plot.X + relative * plot.Width; var label = date == start || date == end || (date - start).Days % (totalDays < 8 ? 1 : 7) == 0;
            graphics.DrawLine(XPens.Gray, xx, plot.Bottom, xx, plot.Bottom + (label ? 4 : 2));
            if (label) graphics.DrawString(date.ToString("dd/MM"), Axis, XBrushes.DimGray, new XRect(xx - 14, plot.Bottom + 5, 28, 9), XStringFormats.TopCenter);
        }
        graphics.DrawString("Día (dd/MM), hora del registrador sin zona inferida", Axis, XBrushes.DimGray, new XRect(plot.X, plot.Bottom + 20, plot.Width, 9), XStringFormats.TopCenter);
    }

    private static (decimal Min, decimal Max) Range(IEnumerable<decimal> input, params decimal[] limits)
    {
        var values = input.Concat(limits).ToList(); if (values.Count == 0) return (0, 1); var min = values.Min(); var max = values.Max(); var padding = Math.Max(.5m, (max - min) * .1m); return (min - padding, max + padding);
    }

}
