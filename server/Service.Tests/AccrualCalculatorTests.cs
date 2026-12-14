using Infra.Dtos;
using Infra.Entities;
using Service.Accrual;
using Xunit;

namespace Service.Tests;

public class AccrualCalculatorTests
{
    private static readonly DateOnly December = new(2026, 12, 1);

    private static Employee Employee(DateOnly? start = null, DateOnly? end = null) =>
        TestData.NewEmployee(start, end);

    private static AccrualCalculation Calculate(
        string type,
        Employee? employee = null,
        DateOnly? month = null,
        List<HolidayRule>? rules = null,
        List<EmployeeSchedule>? schedules = null)
    {
        return AccrualCalculator.Calculate(
            employee ?? Employee(),
            type,
            month ?? December,
            rules ?? TestData.DefaultRules(),
            schedules ?? TestData.FullTimeSchedules());
    }

    [Fact]
    public void PeriodFor_Weeks1To5_SeptemberStartsANewPeriod()
    {
        var period = AccrualCalculator.PeriodFor(HolidayTypes.Weeks1To5, 2026, 9);

        Assert.Equal(new DateOnly(2026, 9, 1), period.Start);
        Assert.Equal(new DateOnly(2027, 8, 31), period.End);
    }

    [Fact]
    public void PeriodFor_Weeks1To5_JanuaryToAugustBelongToThePeriodStartedLastSeptember()
    {
        var january = AccrualCalculator.PeriodFor(HolidayTypes.Weeks1To5, 2027, 1);
        var august = AccrualCalculator.PeriodFor(HolidayTypes.Weeks1To5, 2027, 8);

        Assert.Equal(new DateOnly(2026, 9, 1), january.Start);
        Assert.Equal(new DateOnly(2027, 8, 31), january.End);
        Assert.Equal(january, august);
    }

    [Fact]
    public void PeriodFor_Week6_IsTheCalendarYear()
    {
        var period = AccrualCalculator.PeriodFor(HolidayTypes.Week6, 2026, 12);

        Assert.Equal(new DateOnly(2026, 1, 1), period.Start);
        Assert.Equal(new DateOnly(2026, 12, 31), period.End);
    }

    [Fact]
    public void Weeks1To5_FullTimeFullMonth_EarnsTwoPointZeroEightDaysInHours()
    {
        var result = Calculate(HolidayTypes.Weeks1To5);

        Assert.Equal(AccrualStatuses.Calculated, result.Status);
        Assert.Equal(15.39m, result.Hours);
        Assert.Equal(new DateOnly(2026, 9, 1), result.PeriodStart);
    }

    [Fact]
    public void Week6_FullTimeFullMonth_EarnsThreePointZeroEightThreeHours()
    {
        var result = Calculate(HolidayTypes.Week6);

        Assert.Equal(3.08m, result.Hours);
        Assert.Equal(new DateOnly(2026, 1, 1), result.PeriodStart);
    }

    [Fact]
    public void PartTime_ScalesBothAccountsByTheWeeklyHours()
    {
        var schedules = new List<EmployeeSchedule>
        {
            TestData.Schedule(TestData.PartTimeSchedule(), new DateOnly(2020, 1, 1))
        };

        Assert.Equal(9.36m, Calculate(HolidayTypes.Weeks1To5, schedules: schedules).Hours);
        Assert.Equal(1.87m, Calculate(HolidayTypes.Week6, schedules: schedules).Hours);
    }

    [Fact]
    public void StartingMidMonth_EarnsForTheExactDaysEmployed()
    {
        var employee = Employee(start: new DateOnly(2026, 12, 16));

        Assert.Equal(7.94m, Calculate(HolidayTypes.Weeks1To5, employee).Hours);
    }

    [Fact]
    public void LeavingMidMonth_EarnsForTheExactDaysEmployed()
    {
        var employee = Employee(end: new DateOnly(2026, 12, 10));

        Assert.Equal(4.97m, Calculate(HolidayTypes.Weeks1To5, employee).Hours);
    }

    [Fact]
    public void StartingAndLeavingInTheSameMonth_CountsOnlyTheDaysBetween()
    {
        var employee = Employee(start: new DateOnly(2026, 12, 10), end: new DateOnly(2026, 12, 20));

        Assert.Equal(5.46m, Calculate(HolidayTypes.Weeks1To5, employee).Hours);
    }

    [Fact]
    public void LeapFebruary_UsesTwentyNineDays()
    {
        var employee = Employee(start: new DateOnly(2028, 2, 15));

        var result = Calculate(HolidayTypes.Weeks1To5, employee, new DateOnly(2028, 2, 1));

        Assert.Equal(7.96m, result.Hours);
    }

    [Fact]
    public void MonthBeforeTheEmployeeStarts_IsNotEmployed()
    {
        var employee = Employee(start: new DateOnly(2027, 1, 15));

        Assert.Equal(AccrualStatuses.NotEmployed, Calculate(HolidayTypes.Weeks1To5, employee).Status);
    }

    [Fact]
    public void MonthAfterTheEmployeeLeaves_IsNotEmployed()
    {
        var employee = Employee(end: new DateOnly(2026, 11, 30));

        Assert.Equal(AccrualStatuses.NotEmployed, Calculate(HolidayTypes.Weeks1To5, employee).Status);
    }

    [Fact]
    public void RuleChange_AppliesFromItsStartDateAndNotBefore()
    {
        var rules = new List<HolidayRule>
        {
            new()
            {
                HolidayType = HolidayTypes.Weeks1To5, AccrualAmount = 2.08m, AccrualUnit = "Days",
                ValidFrom = new DateOnly(2020, 9, 1), ValidTo = new DateOnly(2027, 1, 31)
            },
            new()
            {
                HolidayType = HolidayTypes.Weeks1To5, AccrualAmount = 2.16m, AccrualUnit = "Days",
                ValidFrom = new DateOnly(2027, 2, 1)
            }
        };

        var january = Calculate(HolidayTypes.Weeks1To5, month: new DateOnly(2027, 1, 1), rules: rules);
        var february = Calculate(HolidayTypes.Weeks1To5, month: new DateOnly(2027, 2, 1), rules: rules);

        Assert.Equal(15.39m, january.Hours);
        Assert.Equal(15.98m, february.Hours);
    }

    [Fact]
    public void MissingRule_IsReported()
    {
        var result = Calculate(HolidayTypes.Weeks1To5, rules: new List<HolidayRule>());

        Assert.Equal(AccrualStatuses.NoRule, result.Status);
        Assert.Equal(0m, result.Hours);
    }

    [Fact]
    public void MissingSchedule_IsReported()
    {
        var result = Calculate(HolidayTypes.Weeks1To5, schedules: new List<EmployeeSchedule>());

        Assert.Equal(AccrualStatuses.NoSchedule, result.Status);
    }

    [Fact]
    public void UnknownRuleUnit_IsReported()
    {
        var rules = new List<HolidayRule>
        {
            new()
            {
                HolidayType = HolidayTypes.Weeks1To5, AccrualAmount = 2.08m, AccrualUnit = "Weeks",
                ValidFrom = new DateOnly(2020, 9, 1)
            }
        };

        Assert.Equal(AccrualStatuses.UnknownUnit, Calculate(HolidayTypes.Weeks1To5, rules: rules).Status);
    }

    [Fact]
    public void ScheduleChangeInsideTheMonth_UsesTheScheduleOnTheFirstEmployedDay()
    {
        var schedules = new List<EmployeeSchedule>
        {
            TestData.Schedule(TestData.FullTimeSchedule(), new DateOnly(2020, 1, 1), new DateOnly(2026, 12, 14)),
            TestData.Schedule(TestData.SixHourSchedule(), new DateOnly(2026, 12, 15))
        };

        var fullMonth = Calculate(HolidayTypes.Weeks1To5, schedules: schedules);
        var startsAfterChange = Calculate(
            HolidayTypes.Weeks1To5, Employee(start: new DateOnly(2026, 12, 16)), schedules: schedules);

        Assert.Equal(15.39m, fullMonth.Hours);
        Assert.Equal(6.44m, startsAfterChange.Hours);
    }

    [Fact]
    public void ValidateMonth_AcceptsThePastAndTheCurrentMonth()
    {
        Assert.Null(AccrualCalculator.ValidateMonth(2026, 11, TestData.Today));
        Assert.Null(AccrualCalculator.ValidateMonth(2025, 1, TestData.Today));
    }

    [Fact]
    public void ValidateMonth_RejectsFutureMonthsAndOutOfRangeValues()
    {
        Assert.NotNull(AccrualCalculator.ValidateMonth(2026, 12, TestData.Today));
        Assert.NotNull(AccrualCalculator.ValidateMonth(2026, 13, TestData.Today));
        Assert.NotNull(AccrualCalculator.ValidateMonth(2026, 0, TestData.Today));
        Assert.NotNull(AccrualCalculator.ValidateMonth(1999, 5, TestData.Today));
    }
}