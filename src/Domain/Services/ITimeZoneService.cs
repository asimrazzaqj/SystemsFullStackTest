namespace Domain.Services;

public interface ITimeZoneService
{
    DateTime GetSydneyTime(DateTime utcNow);
}
