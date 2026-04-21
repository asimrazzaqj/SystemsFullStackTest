namespace Domain.Services;

public class TimeZoneService : ITimeZoneService
{
    public DateTime GetSydneyTime(DateTime utcNow)
    {
        try
        {
            var tz = TimeZoneInfo.FindSystemTimeZoneById("AUS Eastern Standard Time");
            return TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc), tz);
        }
        catch
        {
            // If the timezone ID isn't available, fall back to UTC (still deterministic).
            return DateTime.SpecifyKind(utcNow, DateTimeKind.Utc);
        }
    }
}
