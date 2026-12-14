using Infra.Dtos;
using Infra.Entities;

namespace Service.Accrual;

public static class AccrualPlanner
{
    private static readonly string[] Accounts = { HolidayTypes.Weeks1To5, HolidayTypes.Week6 };

    public static List<AccrualLineDto> Plan(
        DateOnly monthStart,
        IReadOnlyList<Employee> employees,
        IReadOnlyDictionary<int, List<EmployeeSchedule>> schedulesByEmployee,
        IReadOnlyList<HolidayRule> rules,
        ISet<(int EmployeeId, string HolidayType)> alreadyCredited)
    {
        var lines = new List<AccrualLineDto>();

        foreach (var employee in employees.OrderBy(e => e.LastName).ThenBy(e => e.FirstName).ThenBy(e => e.EmployeeId))
        {
            var schedules = schedulesByEmployee.TryGetValue(employee.EmployeeId, out var found)
                ? found
                : new List<EmployeeSchedule>();

            foreach (var account in Accounts)
            {
                var calculation = AccrualCalculator.Calculate(employee, account, monthStart, rules, schedules);

                if (calculation.Status == AccrualStatuses.NotEmployed) continue;

                var status = calculation.Status;

                if (status == AccrualStatuses.Calculated)
                {
                    status = alreadyCredited.Contains((employee.EmployeeId, account))
                        ? AccrualStatuses.AlreadyCredited
                        : AccrualStatuses.WouldCredit;
                }

                lines.Add(new AccrualLineDto
                {
                    EmployeeId = employee.EmployeeId,
                    EmployeeName = $"{employee.FirstName} {employee.LastName}".Trim(),
                    HolidayType = account,
                    PeriodStart = calculation.PeriodStart,
                    PeriodEnd = calculation.PeriodEnd,
                    Hours = calculation.Hours,
                    Status = status
                });
            }
        }

        return lines;
    }

    public static AccrualRunResultDto Summarize(int year, int month, bool dryRun, List<AccrualLineDto> lines)
    {
        return new AccrualRunResultDto
        {
            Year = year,
            Month = month,
            DryRun = dryRun,
            Credited = lines.Count(l => l.Status == AccrualStatuses.Credited),
            WouldCredit = lines.Count(l => l.Status == AccrualStatuses.WouldCredit),
            AlreadyCredited = lines.Count(l => l.Status == AccrualStatuses.AlreadyCredited),
            Skipped = lines.Count(l => l.Status == AccrualStatuses.NoRule
                                       || l.Status == AccrualStatuses.UnknownUnit
                                       || l.Status == AccrualStatuses.NoSchedule),
            Failed = lines.Count(l => l.Status == AccrualStatuses.Failed),
            TotalHours = lines
                .Where(l => l.Status == AccrualStatuses.Credited || l.Status == AccrualStatuses.WouldCredit)
                .Sum(l => l.Hours),
            Lines = lines
        };
    }

    public static List<AccrualHistoryItemDto> WithRunningTotals(IEnumerable<AccrualHistoryItemDto> items)
    {
        var totals = new Dictionary<(string HolidayType, DateOnly PeriodStart), decimal>();
        var result = new List<AccrualHistoryItemDto>();

        foreach (var item in items.OrderBy(i => i.Month).ThenBy(i => i.HolidayType))
        {
            var key = (item.HolidayType, item.PeriodStart);
            totals.TryGetValue(key, out var running);
            running += item.Hours;
            totals[key] = running;

            result.Add(new AccrualHistoryItemDto
            {
                Month = item.Month,
                HolidayType = item.HolidayType,
                PeriodStart = item.PeriodStart,
                PeriodEnd = item.PeriodEnd,
                Hours = item.Hours,
                RunningTotalHours = running
            });
        }

        return result;
    }
}