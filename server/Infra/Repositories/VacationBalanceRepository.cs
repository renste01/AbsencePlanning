using Infra.Database;
using Infra.Dtos;
using Infra.Entities;
using LinqToDB;
using LinqToDB.Async;

namespace Infra.Repositories;

public class VacationBalanceRepository(DatabaseConnection db)
{
    public async Task<bool> EmployeeExistsAsync(int employeeId)
    {
        return await db.GetTable<Employee>().AnyAsync(e => e.EmployeeId == employeeId);
    }

    public async Task<List<VacationBalance>> GetBalancesAsync(int employeeId)
    {
        return await db.GetTable<VacationBalance>()
            .Where(b => b.EmployeeId == employeeId)
            .OrderBy(b => b.PeriodStartDate)
            .ToListAsync();
    }

    public async Task<List<PlannedVacationDay>> GetPlannedDaysAsync(int employeeId, DateOnly fromDate)
    {
        return await (
            from d in db.GetTable<VacationRequestDay>()
            join r in db.GetTable<VacationRequest>() on d.VacationRequestId equals r.VacationRequestId
            where r.EmployeeId == employeeId
                  && d.Date >= fromDate
                  // Sick days are not counted as planned vacation
                  && !db.GetTable<VacationObstacle>().Any(o =>
                      o.VacationRequestId == r.VacationRequestId &&
                      o.Date == d.Date &&
                      o.HoursReturned > 0)
                  && (r.RequestStatus == RequestStatuses.Approved
                      || r.RequestStatus == RequestStatuses.CancellationRequested)
            select new PlannedVacationDay
            {
                HolidayType = r.HolidayType,
                Date = d.Date,
                Hours = d.Hours
            }).ToListAsync();
    }

    public async Task<List<HolidayRule>> GetHolidayRulesAsync()
    {
        return await db.GetTable<HolidayRule>().ToListAsync();
    }

    public async Task<List<EmployeeSchedule>> GetSchedulesAsync(int employeeId)
    {
        return await (
            from p in db.GetTable<WorkSchedulePeriod>()
            join s in db.GetTable<WorkSchedule>() on p.WorkScheduleId equals s.WorkScheduleId
            where p.EmployeeId == employeeId
            select new EmployeeSchedule
            {
                StartDate = p.StartDate,
                EndDate = p.EndDate,
                Schedule = s
            }).ToListAsync();
    }

    public async Task<List<VacationTransferRequestDto>> GetTransferRequestsAsync(int employeeId)
    {
        return await (
            from transfer in db.GetTable<VacationTransferRequest>()
            join fromBalance in db.GetTable<VacationBalance>()
                on transfer.FromVacationBalanceId equals fromBalance.VacationBalanceId
            join toBalance in db.GetTable<VacationBalance>()
                on transfer.ToVacationBalanceId equals toBalance.VacationBalanceId
            where transfer.EmployeeId == employeeId
            orderby transfer.RequestedAt descending
            select new VacationTransferRequestDto
            {
                VacationTransferRequestId = transfer.VacationTransferRequestId,
                HolidayType = fromBalance.HolidayType,
                FromVacationBalanceId = transfer.FromVacationBalanceId,
                FromPeriodStart = fromBalance.PeriodStartDate,
                ToVacationBalanceId = transfer.ToVacationBalanceId,
                ToPeriodStart = toBalance.PeriodStartDate,
                Hours = transfer.Hours,
                Status = transfer.Status,
                RequestedAt = transfer.RequestedAt,
                RejectionReason = transfer.RejectionReason
            }).ToListAsync();
    }

    public async Task<int> InsertTransferRequestAsync(VacationTransferRequest request)
    {
        return await db.InsertWithInt32IdentityAsync(request);
    }
}