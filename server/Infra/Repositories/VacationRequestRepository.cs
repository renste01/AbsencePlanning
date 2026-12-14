using Infra.Database;
using Infra.Dtos;
using Infra.Entities;
using LinqToDB;
using LinqToDB.Async;

namespace Infra.Repositories;

public class VacationRequestRepository(DatabaseConnection db)
{
    public async Task<Employee?> GetEmployeeAsync(int employeeId)
    {
        return await db.GetTable<Employee>().FirstOrDefaultAsync(e => e.EmployeeId == employeeId);
    }

    public async Task<List<PublicHoliday>> GetPublicHolidaysAsync(DateOnly fromDate, DateOnly toDate)
    {
        return await db.GetTable<PublicHoliday>()
            .Where(h => h.Date >= fromDate && h.Date <= toDate)
            .ToListAsync();
    }

    public async Task<List<PlannedVacationDay>> GetReservedDaysAsync(int employeeId, DateOnly fromDate)
    {
        return await (
            from d in db.GetTable<VacationRequestDay>()
            join r in db.GetTable<VacationRequest>() on d.VacationRequestId equals r.VacationRequestId
            where r.EmployeeId == employeeId
                  && d.Date >= fromDate
                  && !db.GetTable<VacationObstacle>().Any(o =>
                      o.VacationRequestId == r.VacationRequestId &&
                      o.Date == d.Date &&
                      o.HoursReturned > 0)
                  && (r.RequestStatus == RequestStatuses.Pending
                      || r.RequestStatus == RequestStatuses.Approved
                      || r.RequestStatus == RequestStatuses.CancellationRequested)
            select new PlannedVacationDay
            {
                VacationRequestId = r.VacationRequestId,
                HolidayType = r.HolidayType,
                Date = d.Date,
                Hours = d.Hours
            }).ToListAsync();
    }

    public async Task<List<EmployeeVacationRequestDto>> GetEmployeeRequestsAsync(int employeeId)
    {
        var requests = await db.GetTable<VacationRequest>()
            .Where(r => r.EmployeeId == employeeId)
            .OrderByDescending(r => r.RequestedAt)
            .ToListAsync();

        if (requests.Count == 0) return new List<EmployeeVacationRequestDto>();

        var requestIds = requests.Select(r => r.VacationRequestId).ToList();
        var days = await db.GetTable<VacationRequestDay>()
            .Where(d => requestIds.Contains(d.VacationRequestId))
            .ToListAsync();
        var cancellations = await db.GetTable<VacationCancellationRequest>()
            .Where(c => requestIds.Contains(c.VacationRequestId))
            .OrderByDescending(c => c.RequestedAt)
            .ToListAsync();
        var daysByRequest = days.GroupBy(d => d.VacationRequestId)
            .ToDictionary(g => g.Key, g => g.Count());
        var cancellationByRequest = cancellations
            .GroupBy(c => c.VacationRequestId)
            .ToDictionary(g => g.Key, g => g.First());

        return requests.Select(request =>
        {
            cancellationByRequest.TryGetValue(request.VacationRequestId, out var cancellation);
            return new EmployeeVacationRequestDto
            {
                VacationRequestId = request.VacationRequestId,
                HolidayType = request.HolidayType,
                StartDate = request.StartDate,
                EndDate = request.EndDate,
                TotalDays = daysByRequest.GetValueOrDefault(request.VacationRequestId),
                RequestedHours = request.RequestedHours,
                RequestStatus = request.RequestStatus,
                RequestedAt = request.RequestedAt,
                ProcessedAt = request.ProcessedAt,
                RejectionReason = request.RejectionReason,
                CancellationStatus = cancellation?.Status,
                CancellationRequestedAt = cancellation?.RequestedAt,
                CancellationRejectionReason = cancellation?.RejectionReason
            };
        }).ToList();
    }

    public async Task<VacationRequest?> GetEmployeeRequestAsync(int employeeId, int vacationRequestId)
    {
        return await db.GetTable<VacationRequest>()
            .FirstOrDefaultAsync(r =>
                r.EmployeeId == employeeId && r.VacationRequestId == vacationRequestId);
    }

    public async Task<bool> CreateCancellationRequestAsync(
        int employeeId, int vacationRequestId, DateTime requestedAt)
    {
        using var transaction = await db.BeginTransactionAsync();

        var updated = await db.GetTable<VacationRequest>()
            .Where(r => r.EmployeeId == employeeId
                        && r.VacationRequestId == vacationRequestId
                        && r.RequestStatus == RequestStatuses.Approved)
            .Set(r => r.RequestStatus, RequestStatuses.CancellationRequested)
            .UpdateAsync();

        if (updated != 1) return false;

        await db.InsertAsync(new VacationCancellationRequest
        {
            VacationRequestId = vacationRequestId,
            Status = RequestStatuses.Pending,
            RequestedAt = requestedAt
        });

        await transaction.CommitAsync();
        return true;
    }

    public async Task<int> InsertRequestAsync(VacationRequest request, IReadOnlyList<VacationRequestDay> days)
    {
        using var transaction = await db.BeginTransactionAsync();

        var requestId = await db.InsertWithInt32IdentityAsync(request);

        foreach (var day in days)
        {
            day.VacationRequestId = requestId;
            await db.InsertAsync(day);
        }

        await transaction.CommitAsync();
        return requestId;
    }
}