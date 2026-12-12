using System.Globalization;
using QMSFlowDoc.Web.Services;

namespace QMSFlowDoc.Tests.Compliance;

public sealed class InventoryPdfCalendarTests
{
    [Theory]
    [InlineData("2026-10-28T22:59:59Z",1,"2026-10-28",false)]
    [InlineData("2026-10-28T23:00:00Z",1,"2026-10-28",true)]
    [InlineData("2026-10-28T23:30:00Z",1,"2026-10-29",false)]
    [InlineData("2026-10-28T23:30:00Z",1,"2026-10-30",false)]
    [InlineData("2026-10-29T03:59:59Z",-4,"2026-10-28",false)]
    [InlineData("2026-10-29T04:00:00Z",-4,"2026-10-28",true)]
    public void ExpiryUsesLocalDayAndIncludesExpiryDate(string utc,int offset,string expiry,bool expected)
    {
        var zone=TimeZoneInfo.CreateCustomTimeZone("QA-OFFSET-"+offset,TimeSpan.FromHours(offset),"QA","QA");
        var captured=DateTime.Parse(utc,CultureInfo.InvariantCulture,DateTimeStyles.AdjustToUniversal|DateTimeStyles.AssumeUniversal);
        var recorded=DateTime.ParseExact(expiry,"yyyy-MM-dd",CultureInfo.InvariantCulture);
        Assert.Equal(expected,InventoryPdfCalendar.IsPastExpiry(recorded,captured,zone));
    }
    [Fact] public void MissingDatesAreNotInventedAsExpired()
    {
        var capture=new DateTime(2026,10,28,23,30,0,DateTimeKind.Utc);
        Assert.False(InventoryPdfCalendar.IsPastExpiry(null,capture,TimeZoneInfo.Utc));
        Assert.False(InventoryPdfCalendar.IsPastExpiry(DateTime.MinValue,capture,TimeZoneInfo.Utc));
    }
}
