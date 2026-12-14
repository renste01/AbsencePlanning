using Infra.Dtos;
using Infra.Entities;
using Service.Accrual;
using Xunit;

namespace Service.Tests;

public class AccrualPlannerTests
{
    private static readonly DateOnly December = new(2026, 12, 1);

    private static Employee Person(int id, string first, string last, DateOnly? start = null, DateOnly? end = null) => new()
    {
        EmployeeId = id,
        FirstName = first,
        LastName = last,
        EmployeeStartDate = start ?? new DateOnly(2020, 1, 1),
        EmployeeEndDate = end
    };

    private static Dictionary<int, List<EmployeeSchedule>> Schedules(params int[] employeeIds) =>
        employeeIds.ToDictionary(id => id, _ => TestData.FullTimeSchedules());

    private static List<AccrualLineDto> Plan(
        List<Employee> employees,
        Dictionary<int, List<EmployeeSchedule>> schedules,
        HashSet<(int, string)>? credited = null)
    {
        return AccrualPlanner.Plan(
            December, employees, schedules, TestData.DefaultRules(), credited ?? new HashSet<(int, string)>());
    }

    [Fact]
    public void Plan_CreatesOneLinePerEmployeeAndAccount_SortedByName()
    {
        var employees = new List<Employee>
        {
            Person(2, "Zoe", "Berg"),
            Person(1, "Anna", "Aagaard")
        };

        var lines = Plan(employees, Schedules(1, 2));

        Assert.Equal(4, lines.Count);
        Assert.Equal(1, lines[0].EmployeeId);
        Assert.Equal("Anna Aagaard", lines[0].EmployeeName);
        Assert.Equal(HolidayTypes.Weeks1To5, lines[0].HolidayType);
        Assert.Equal(HolidayTypes.Week6, lines[1].HolidayType);
        Assert.Equal(2, lines[2].EmployeeId);
        Assert.True(lines.All(l => l.Status == AccrualStatuses.WouldCredit));
    }

    [Fact]
    public void Plan_LeavesOutEmployeesWhoAreNotEmployedThatMonth()
    {
        var employees = new List<Employee>
        {
            Person(1, "Anna", "Aagaard"),
            Person(2, "Late", "Starter", start: new DateOnly(2027, 3, 1)),
            Person(3, "Early", "Leaver", end: new DateOnly(2026, 6, 30))
        };

        var lines = Plan(employees, Schedules(1, 2, 3));

        Assert.True(lines.All(l => l.EmployeeId == 1));
    }

    [Fact]
    public void Plan_MarksOnlyTheAlreadyCreditedAccountAsAlreadyCredited()
    {
        var employees = new List<Employee> { Person(1, "Anna", "Aagaard") };
        var credited = new HashSet<(int, string)> { (1, HolidayTypes.Weeks1To5) };

        var lines = Plan(employees, Schedules(1), credited);

        Assert.Equal(AccrualStatuses.AlreadyCredited, lines.Single(l => l.HolidayType == HolidayTypes.Weeks1To5).Status);
        Assert.Equal(AccrualStatuses.WouldCredit, lines.Single(l => l.HolidayType == HolidayTypes.Week6).Status);
    }

    [Fact]
    public void Plan_EmployeeWithoutSchedule_GetsAZeroHourLineWithTheReason()
    {
        var employees = new List<Employee> { Person(1, "Anna", "Aagaard") };

        var lines = Plan(employees, new Dictionary<int, List<EmployeeSchedule>>());

        Assert.True(lines.All(l => l.Status == AccrualStatuses.NoSchedule && l.Hours == 0m));
    }

    [Fact]
    public void Plan_CarriesThePeriodForEachAccount()
    {
        var employees = new List<Employee> { Person(1, "Anna", "Aagaard") };

        var lines = Plan(employees, Schedules(1));

        var weeks = lines.Single(l => l.HolidayType == HolidayTypes.Weeks1To5);
        var week6 = lines.Single(l => l.HolidayType == HolidayTypes.Week6);

        Assert.Equal(new DateOnly(2026, 9, 1), weeks.PeriodStart);
        Assert.Equal(new DateOnly(2027, 8, 31), weeks.PeriodEnd);
        Assert.Equal(new DateOnly(2026, 1, 1), week6.PeriodStart);
    }

    [Fact]
    public void Summarize_CountsEachStatusAndSumsTheHoursToBeCredited()
    {
        var lines = new List<AccrualLineDto>
        {
            new() { Status = AccrualStatuses.Credited, Hours = 15.39m },
            new() { Status = AccrualStatuses.Credited, Hours = 3.08m },
            new() { Status = AccrualStatuses.AlreadyCredited, Hours = 10m },
            new() { Status = AccrualStatuses.NoRule },
            new() { Status = AccrualStatuses.NoSchedule },
            new() { Status = AccrualStatuses.Failed, Hours = 5m }
        };

        var result = AccrualPlanner.Summarize(2026, 12, false, lines);

        Assert.Equal(2, result.Credited);
        Assert.Equal(1, result.AlreadyCredited);
        Assert.Equal(2, result.Skipped);
        Assert.Equal(1, result.Failed);
        Assert.Equal(18.47m, result.TotalHours);
        Assert.False(result.DryRun);
    }

    [Fact]
    public void Summarize_DryRun_CountsWouldCredit()
    {
        var lines = new List<AccrualLineDto>
        {
            new() { Status = AccrualStatuses.WouldCredit, Hours = 15.39m }
        };

        var result = AccrualPlanner.Summarize(2026, 12, true, lines);

        Assert.Equal(1, result.WouldCredit);
        Assert.Equal(0, result.Credited);
        Assert.Equal(15.39m, result.TotalHours);
    }

    [Fact]
    public void WithRunningTotals_AccumulatesPerAccountAndRestartsInANewPeriod()
    {
        var items = new List<AccrualHistoryItemDto>
        {
            Item(new DateOnly(2026, 10, 1), HolidayTypes.Weeks1To5, new DateOnly(2025, 9, 1), 15m),
            Item(new DateOnly(2026, 9, 1), HolidayTypes.Weeks1To5, new DateOnly(2026, 9, 1), 15m),
            Item(new DateOnly(2026, 10, 1), HolidayTypes.Weeks1To5, new DateOnly(2026, 9, 1), 15m),
            Item(new DateOnly(2026, 10, 1), HolidayTypes.Week6, new DateOnly(2026, 1, 1), 3m),
            Item(new DateOnly(2026, 11, 1), HolidayTypes.Week6, new DateOnly(2026, 1, 1), 3m)
        };

        var result = AccrualPlanner.WithRunningTotals(items);

        var weeksNewPeriod = result.Where(i => i.HolidayType == HolidayTypes.Weeks1To5
                                               && i.PeriodStart == new DateOnly(2026, 9, 1)).ToList();
        var week6 = result.Where(i => i.HolidayType == HolidayTypes.Week6).ToList();

        Assert.Equal(15m, weeksNewPeriod[0].RunningTotalHours);
        Assert.Equal(30m, weeksNewPeriod[1].RunningTotalHours);
        Assert.Equal(3m, week6[0].RunningTotalHours);
        Assert.Equal(6m, week6[1].RunningTotalHours);
        Assert.Equal(15m, result.Single(i => i.PeriodStart == new DateOnly(2025, 9, 1)).RunningTotalHours);
    }

    [Fact]
    public void WithRunningTotals_ReturnsTheItemsInMonthOrder()
    {
        var items = new List<AccrualHistoryItemDto>
        {
            Item(new DateOnly(2026, 11, 1), HolidayTypes.Week6, new DateOnly(2026, 1, 1), 3m),
            Item(new DateOnly(2026, 10, 1), HolidayTypes.Week6, new DateOnly(2026, 1, 1), 3m)
        };

        var result = AccrualPlanner.WithRunningTotals(items);

        Assert.Equal(new DateOnly(2026, 10, 1), result[0].Month);
        Assert.Equal(new DateOnly(2026, 11, 1), result[1].Month);
    }

    private static AccrualHistoryItemDto Item(DateOnly month, string type, DateOnly periodStart, decimal hours) => new()
    {
        Month = month,
        HolidayType = type,
        PeriodStart = periodStart,
        PeriodEnd = periodStart.AddYears(1).AddDays(-1),
        Hours = hours
    };
}