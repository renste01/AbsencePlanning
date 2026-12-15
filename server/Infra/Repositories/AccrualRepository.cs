using Infra.Database;
using Infra.Dtos;
using Infra.Entities;
using LinqToDB;
using LinqToDB.Async;

namespace Infra.Repositories;

public class AccrualRepository(DatabaseConnection db)
{
    public async Task<List<Employee>> GetEmployeesEmployedAsync(DateOnly monthStart, DateOnly monthEnd)
    {
        return await db.GetTable<Employee>()
            .Where(e => e.EmployeeStartDate <= monthEnd
                        && (e.EmployeeEndDate == null || e.EmployeeEndDate >= monthStart))
            .ToListAsync();
    }

    public async Task<Dictionary<int, List<EmployeeSchedule>>> GetSchedulesAsync(List<int> employeeIds)
    {
        var rows = await (
            from p in db.GetTable<WorkSchedulePeriod>()
            join s in db.GetTable<WorkSchedule>() on p.WorkScheduleId equals s.WorkScheduleId
            where employeeIds.Contains(p.EmployeeId)
            select new EmployeeSchedule
            {
                EmployeeId = p.EmployeeId,
                StartDate = p.StartDate,
                EndDate = p.EndDate,
                Schedule = s
            }).ToListAsync();

        return rows.GroupBy(r => r.EmployeeId).ToDictionary(g => g.Key, g => g.ToList());
    }

    public async Task<HashSet<(int EmployeeId, string HolidayType)>> GetCreditedAsync(DateOnly monthStart)
    {
        var rows = await (
            from t in db.GetTable<VacationTransaction>()
            join b in db.GetTable<VacationBalance>() on t.VacationBalanceId equals b.VacationBalanceId
            where t.TransactionType == VacationTransactionTypes.Accrual
                  && t.TransactionDate == monthStart
            select new { t.EmployeeId, b.HolidayType }).ToListAsync();

        return rows.Select(r => (r.EmployeeId, r.HolidayType)).ToHashSet();
    }

    public async Task<bool> CreditAsync(
        int employeeId,
        string holidayType,
        DateOnly periodStart,
        DateOnly periodEnd,
        decimal hours,
        DateOnly monthStart)
    {
        using var transaction = await db.BeginTransactionAsync();

        var balance = await db.GetTable<VacationBalance>().FirstOrDefaultAsync(b =>
            b.EmployeeId == employeeId
            && b.HolidayType == holidayType
            && b.PeriodStartDate == periodStart);

        int balanceId;

        if (balance is null)
        {
            balanceId = await db.InsertWithInt32IdentityAsync(new VacationBalance
            {
                EmployeeId = employeeId,
                HolidayType = holidayType,
                PeriodStartDate = periodStart,
                PeriodEndDate = periodEnd,
                EarnedHours = 0m,
                UsedHours = 0m,
                TransferredHours = 0m
            });
        }
        else
        {
            balanceId = balance.VacationBalanceId;
        }

        var alreadyCredited = await db.GetTable<VacationTransaction>().AnyAsync(t =>
            t.VacationBalanceId == balanceId
            && t.TransactionType == VacationTransactionTypes.Accrual
            && t.TransactionDate == monthStart);

        if (alreadyCredited) return false;

        await db.GetTable<VacationBalance>()
            .Where(b => b.VacationBalanceId == balanceId)
            .Set(b => b.EarnedHours, b => b.EarnedHours + hours)
            .UpdateAsync();

        await db.InsertAsync(new VacationTransaction
        {
            EmployeeId = employeeId,
            VacationBalanceId = balanceId,
            TransactionType = VacationTransactionTypes.Accrual,
            Hours = hours,
            TransactionDate = monthStart
        });

        await transaction.CommitAsync();
        return true;
    }

    public async Task<int?> GetEmployeeIdForUserAsync(int userAccountId)
    {
        var account = await db.GetTable<UserAccount>()
            .FirstOrDefaultAsync(a => a.UserAccountId == userAccountId && !a.IsDeleted);
        return account?.EmployeeId;
    }

    public async Task<List<AccrualHistoryItemDto>> GetHistoryAsync(int employeeId)
    {
        return await (
            from t in db.GetTable<VacationTransaction>()
            join b in db.GetTable<VacationBalance>() on t.VacationBalanceId equals b.VacationBalanceId
            where t.EmployeeId == employeeId
                  && t.TransactionType == VacationTransactionTypes.Accrual
            orderby t.TransactionDate
            select new AccrualHistoryItemDto
            {
                Month = t.TransactionDate,
                HolidayType = b.HolidayType,
                PeriodStart = b.PeriodStartDate,
                PeriodEnd = b.PeriodEndDate,
                Hours = t.Hours
            }).ToListAsync();
    }
}