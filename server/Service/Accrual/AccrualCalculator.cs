using Infra.Dtos;
using Infra.Entities;
using Service.VacationBalances;
using Service.WorkSchedules;

namespace Service.Accrual;

public class AccrualCalculation
{
    public string Status { get; set; } = AccrualStatuses.Calculated;
    public decimal Hours { get; set; }
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
}

public static class AccrualCalculator
{
    public static (DateOnly Start, DateOnly End) PeriodFor(string holidayType, int year, int month)
    {
        if (holidayType == HolidayTypes.Week6)
            return (new DateOnly(year, 1, 1), new DateOnly(year, 12, 31));

        var startYear = month >= 9 ? year : year - 1;
        return (new DateOnly(startYear, 9, 1), new DateOnly(startYear + 1, 8, 31));
    }

    public static string? ValidateMonth(int year, int month, DateOnly today)
    {
        if (month < 1 || month > 12) return "The month must be between 1 and 12.";
        if (year < 2000 || year > 2100) return "The year must be between 2000 and 2100.";
        if (new DateOnly(year, month, 1) > today) return "Accrual cannot be run for a future month.";
        return null;
    }

    public static AccrualCalculation Calculate(
        Employee employee,
        string holidayType,
        DateOnly monthStart,
        IReadOnlyList<HolidayRule> rules,
        IReadOnlyList<EmployeeSchedule> schedules)
    {
        var (periodStart, periodEnd) = PeriodFor(holidayType, monthStart.Year, monthStart.Month);
        var calculation = new AccrualCalculation { PeriodStart = periodStart, PeriodEnd = periodEnd };

        var monthEnd = monthStart.AddMonths(1).AddDays(-1);
        var firstDay = employee.EmployeeStartDate > monthStart ? employee.EmployeeStartDate : monthStart;
        var lastDay = employee.EmployeeEndDate is { } end && end < monthEnd ? end : monthEnd;

        if (firstDay > lastDay)
        {
            calculation.Status = AccrualStatuses.NotEmployed;
            return calculation;
        }

        var rule = VacationBalanceCalculator.ActiveRule(holidayType, monthStart, rules);
        if (rule is null)
        {
            calculation.Status = AccrualStatuses.NoRule;
            return calculation;
        }

        var weeklyHours = WorkScheduleCalculator.WeeklyHours(schedules, firstDay);
        if (weeklyHours <= 0)
        {
            calculation.Status = AccrualStatuses.NoSchedule;
            return calculation;
        }

        var monthlyHours = VacationBalanceCalculator.HoursFromRule(rule, weeklyHours);
        if (monthlyHours is null)
        {
            calculation.Status = AccrualStatuses.UnknownUnit;
            return calculation;
        }

        var employedDays = lastDay.DayNumber - firstDay.DayNumber + 1;
        var daysInMonth = DateTime.DaysInMonth(monthStart.Year, monthStart.Month);

        calculation.Hours = Math.Round(
            monthlyHours.Value * employedDays / daysInMonth, 2, MidpointRounding.AwayFromZero);

        return calculation;
    }
}