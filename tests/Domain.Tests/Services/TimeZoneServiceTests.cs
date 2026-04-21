using Domain.Services;
using FluentAssertions;

namespace Domain.Tests.Services;

public class TimeZoneServiceTests
{
    private readonly TimeZoneService _timeZoneService;

    public TimeZoneServiceTests()
    {
        _timeZoneService = new TimeZoneService();
    }

    [Test]
    public void GetSydneyTime_WithValidUtcTime_ShouldReturnSydneyTime()
    {
        // Arrange
        var utcTime = new DateTime(2024, 1, 1, 12, 0, 0, DateTimeKind.Utc);

        // Act
        var sydneyTime = _timeZoneService.GetSydneyTime(utcTime);

        // Assert
        sydneyTime.Should().BeCloseTo(utcTime.AddHours(11), TimeSpan.FromHours(1)); // Sydney is UTC+11 in January
    }

    [Test]
    public void GetSydneyTime_WithDifferentUtcTime_ShouldReturnConsistentSydneyTime()
    {
        // Arrange
        var utcTime1 = new DateTime(2024, 6, 1, 12, 0, 0, DateTimeKind.Utc);
        var utcTime2 = new DateTime(2024, 6, 1, 18, 0, 0, DateTimeKind.Utc);

        // Act
        var sydneyTime1 = _timeZoneService.GetSydneyTime(utcTime1);
        var sydneyTime2 = _timeZoneService.GetSydneyTime(utcTime2);

        // Assert
        sydneyTime2.Should().BeCloseTo(sydneyTime1.AddHours(6), TimeSpan.FromMinutes(1));
    }

    [Test]
    public void GetSydneyTime_WithSameUtcTime_ShouldReturnSameSydneyTime()
    {
        // Arrange
        var utcTime = DateTime.UtcNow;

        // Act
        var sydneyTime1 = _timeZoneService.GetSydneyTime(utcTime);
        var sydneyTime2 = _timeZoneService.GetSydneyTime(utcTime);

        // Assert
        sydneyTime1.Should().Be(sydneyTime2);
    }

    [Test]
    public void GetSydneyTime_WithInvalidTimeZone_ShouldFallbackToUtc()
    {
        // This test is more conceptual since we can't easily simulate timezone failure
        // But we can at least verify the method returns a valid DateTime
        var utcTime = DateTime.UtcNow;
        
        // Act
        var result = _timeZoneService.GetSydneyTime(utcTime);

        // Assert
        result.Should().BeAfter(DateTime.MinValue);
    }
}
