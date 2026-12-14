using Infra;
using Infra.Dtos;
using Infra.Repositories;

namespace Service.Accrual;

public class AccrualService(
    AccrualRepository accruals,
    VacationBalanceRepository balances,
    TimeProvider timeProvider)
{
    public const int CatchUpMonths = 12;

    public DateOnly Today()
    {
        return DateOnly.FromDateTime(timeProvider.GetLocalNow().DateTime);
    }

    public async Task<AccrualRunResultDto> PreviewAsync(int year, int month)
    {
        return await ExecuteAsync(year, month, true);
    }

    public async Task<AccrualRunResultDto> RunAsync(int year, int month)
    {
        return await ExecuteAsync(year, month, false);
    }

    public async Task<List<AccrualRunResultDto>> RunCatchUpAsync()
    {
        var today = Today();
        var month = new DateOnly(today.Year, today.Month, 1).AddMonths(-(CatchUpMonths - 1));
        var results = new List<AccrualRunResultDto>();

        for (var i = 0; i < CatchUpMonths; i++)
        {
            results.Add(await ExecuteAsync(month.Year, month.Month, false));
            month = month.AddMonths(1);
        }

        return results;
    }

    public async Task<List<AccrualHistoryItemDto>?> GetHistoryForUserAsync(int userAccountId)
    {
        var employeeId = await accruals.GetEmployeeIdForUserAsync(userAccountId);
        if (employeeId is null) return null;

        var items = await accruals.GetHistoryAsync(employeeId.Value);
        return AccrualPlanner.WithRunningTotals(items);
    }

    private async Task<AccrualRunResultDto> ExecuteAsync(int year, int month, bool dryRun)
    {
        var monthStart = new DateOnly(year, month, 1);
        var monthEnd = monthStart.AddMonths(1).AddDays(-1);

        var employees = await accruals.GetEmployeesEmployedAsync(monthStart, monthEnd);
        var employeeIds = employees.Select(e => e.EmployeeId).ToList();
        var schedules = await accruals.GetSchedulesAsync(employeeIds);
        var rules = await balances.GetHolidayRulesAsync();
        var credited = await accruals.GetCreditedAsync(monthStart);

        var lines = AccrualPlanner.Plan(monthStart, employees, schedules, rules, credited);

        if (!dryRun)
        {
            foreach (var line in lines.Where(l => l.Status == AccrualStatuses.WouldCredit))
            {
                try
                {
                    var done = await accruals.CreditAsync(
                        line.EmployeeId, line.HolidayType, line.PeriodStart, line.PeriodEnd, line.Hours, monthStart);

                    line.Status = done ? AccrualStatuses.Credited : AccrualStatuses.AlreadyCredited;
                }
                catch (Exception ex)
                {
                    line.Status = AccrualStatuses.Failed;
                    line.Message = ex.Message;
                }
            }
        }

        return AccrualPlanner.Summarize(year, month, dryRun, lines);
    }
}