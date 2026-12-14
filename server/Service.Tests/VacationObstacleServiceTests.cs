using Infra.Entities;
using Service.VacationObstacles;
using Xunit;

namespace Service.Tests;

public class VacationObstacleServiceTests
{
    [Fact]
    public void FirstFiveIllnessDaysDoNotReturnHours()
    {
        var hours = VacationObstacleService.CalculateHoursReturned(
            HolidayTypes.Weeks1To5, 7.5m, true, 5, true, false, false);

        Assert.Equal(0m, hours);
    }

    [Fact]
    public void IllnessAfterFirstFiveDaysReturnsHoursWhenDocumentationWasShown()
    {
        var hours = VacationObstacleService.CalculateHoursReturned(
            HolidayTypes.Weeks1To5, 7.5m, true, 6, true, false, false);

        Assert.Equal(7.5m, hours);
    }

    [Fact]
    public void IllnessAfterFirstFiveDaysNeedsDocumentation()
    {
        var hours = VacationObstacleService.CalculateHoursReturned(
            HolidayTypes.Weeks1To5, 7.5m, true, 6, false, false, false);

        Assert.Equal(0m, hours);
    }

    [Fact]
    public void WeekSixIllnessReturnsHoursOnlyForSpecialCase()
    {
        var withoutSpecialCase = VacationObstacleService.CalculateHoursReturned(
            HolidayTypes.Week6, 7.5m, true, 1, true, false, false);
        var withSpecialCase = VacationObstacleService.CalculateHoursReturned(
            HolidayTypes.Week6, 7.5m, true, 1, false, true, false);

        Assert.Equal(0m, withoutSpecialCase);
        Assert.Equal(7.5m, withSpecialCase);
    }

    [Fact]
    public void OtherHolidayObstaclesReturnHoursImmediately()
    {
        var hours = VacationObstacleService.CalculateHoursReturned(
            HolidayTypes.Weeks1To5, 7.5m, false, 0, false, false, true);

        Assert.Equal(7.5m, hours);
    }
}
