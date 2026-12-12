namespace QMSFlowDoc.Web.Services;

/// <summary>Lot expiry fields are recorded calendar dates, not UTC instants. The expiry day itself is inclusive.</summary>
public static class InventoryPdfCalendar
{
    public static bool IsPastExpiry(DateTime? recordedExpiry, DateTime capturedUtc, TimeZoneInfo serverZone)
    {
        if (!recordedExpiry.HasValue || recordedExpiry.Value == DateTime.MinValue) return false;
        var localDay = TimeZoneInfo.ConvertTimeFromUtc(capturedUtc, serverZone).Date;
        return recordedExpiry.Value.Date < localDay;
    }
}
