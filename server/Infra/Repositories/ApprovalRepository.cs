using Infra.Database;
using Infra.Dtos;
using Infra.Entities;
using LinqToDB;
using LinqToDB.Async;

namespace Infra.Repositories;

public class ApprovalRepository(DatabaseConnection db)
{
    public async Task<UserAccount?> GetAccountAsync(int userAccountId)
    {
        return await db.GetTable<UserAccount>()
            .FirstOrDefaultAsync(a => a.UserAccountId == userAccountId && !a.IsDeleted);
    }

    public async Task<VacationRequest?> GetVacationRequestAsync(int id)
    {
        return await db.GetTable<VacationRequest>().FirstOrDefaultAsync(r => r.VacationRequestId == id);
    }

    public async Task<CancellationWithRequest?> GetCancellationAsync(int id)
    {
        return await (
            from c in db.GetTable<VacationCancellationRequest>()
            join r in db.GetTable<VacationRequest>() on c.VacationRequestId equals r.VacationRequestId
            where c.VacationCancellationRequestId == id
            select new CancellationWithRequest { Cancellation = c, Request = r }).FirstOrDefaultAsync();
    }

    //gets the useraccount by using the employeeid
    public async Task<UserAccount?> GetAccountByEmployeeIdAsync(int employeeId)
    {
        return await db.GetTable<UserAccount>()
            .Where(a => a.EmployeeId == employeeId && !a.IsDeleted)
            .OrderBy(a => a.RoleName == Roles.Employee ? 0 : 1)
            .FirstOrDefaultAsync();
    }
    
    //Gets the useraccount id for the accountant that approves the vacation request
    public async Task<Dictionary<int, UserAccount>> GetAccountsByIdsAsync(List<int> userAccountIds)
    {
        var accounts = await db.GetTable<UserAccount>()
            .Where(a => userAccountIds.Contains(a.UserAccountId))
            .ToListAsync();

        return accounts.ToDictionary(a => a.UserAccountId);
    }
    
    public async Task<VacationTransferRequest?> GetTransferAsync(int id)
    {
        return await db.GetTable<VacationTransferRequest>()
            .FirstOrDefaultAsync(t => t.VacationTransferRequestId == id);
    }

    public async Task<List<VacationRequest>> GetVacationRequestsAsync(bool pending, int limit)
    {
        if (pending)
        {
            return await db.GetTable<VacationRequest>()
                .Where(r => r.RequestStatus == RequestStatuses.Pending)
                .OrderBy(r => r.RequestedAt)
                .Take(limit)
                .ToListAsync();
        }

        return await db.GetTable<VacationRequest>()
            .Where(r => r.RequestStatus != RequestStatuses.Pending)
            .OrderByDescending(r => r.ProcessedAt)
            .Take(limit)
            .ToListAsync();
    }

    public async Task<List<CancellationWithRequest>> GetCancellationsAsync(bool pending, int limit)
    {
        if (pending)
        {
            return await (
                from c in db.GetTable<VacationCancellationRequest>()
                join r in db.GetTable<VacationRequest>() on c.VacationRequestId equals r.VacationRequestId
                where c.Status == RequestStatuses.Pending
                orderby c.RequestedAt
                select new CancellationWithRequest { Cancellation = c, Request = r }).Take(limit).ToListAsync();
        }

        return await (
            from c in db.GetTable<VacationCancellationRequest>()
            join r in db.GetTable<VacationRequest>() on c.VacationRequestId equals r.VacationRequestId
            where c.Status != RequestStatuses.Pending
            orderby c.ProcessedAt descending
            select new CancellationWithRequest { Cancellation = c, Request = r }).Take(limit).ToListAsync();
    }

    public async Task<List<VacationTransferRequest>> GetTransfersAsync(bool pending, int limit)
    {
        if (pending)
        {
            return await db.GetTable<VacationTransferRequest>()
                .Where(t => t.Status == RequestStatuses.Pending)
                .OrderBy(t => t.RequestedAt)
                .Take(limit)
                .ToListAsync();
        }

        return await db.GetTable<VacationTransferRequest>()
            .Where(t => t.Status != RequestStatuses.Pending)
            .OrderByDescending(t => t.ProcessedAt)
            .Take(limit)
            .ToListAsync();
    }

    public async Task<Dictionary<int, EmployeeInfo>> GetEmployeeInfosAsync(List<int> employeeIds)
    {
        var employees = await db.GetTable<Employee>()
            .Where(e => employeeIds.Contains(e.EmployeeId))
            .ToListAsync();

        var accounts = await db.GetTable<UserAccount>()
            .Where(a => employeeIds.Contains(a.EmployeeId) && !a.IsDeleted)
            .ToListAsync();

        return employees.ToDictionary(
            e => e.EmployeeId,
            e => new EmployeeInfo
            {
                Name = $"{e.FirstName} {e.LastName}".Trim(),
                Email = accounts
                    .Where(a => a.EmployeeId == e.EmployeeId)
                    .OrderBy(a => a.RoleName == Roles.Employee ? 0 : 1)
                    .Select(a => a.Email)
                    .FirstOrDefault() ?? string.Empty
            });
    }

    public async Task<Dictionary<int, int>> GetDayCountsAsync(List<int> requestIds)
    {
        var rows = await db.GetTable<VacationRequestDay>()
            .Where(d => requestIds.Contains(d.VacationRequestId))
            .ToListAsync();

        return rows.GroupBy(d => d.VacationRequestId).ToDictionary(g => g.Key, g => g.Count());
    }

    public async Task<List<ColleagueAbsence>> GetColleagueAbsenceAsync(int employeeId, DateOnly start, DateOnly end)
    {
        return await (
            from d in db.GetTable<VacationRequestDay>()
            join r in db.GetTable<VacationRequest>() on d.VacationRequestId equals r.VacationRequestId
            where r.EmployeeId != employeeId
                  && d.Date >= start
                  && d.Date <= end
                  && !db.GetTable<VacationObstacle>().Any(o =>
                      o.VacationRequestId == r.VacationRequestId &&
                      o.Date == d.Date &&
                      o.HoursReturned > 0)
                  && (r.RequestStatus == RequestStatuses.Approved
                      || r.RequestStatus == RequestStatuses.CancellationRequested)
            select new ColleagueAbsence { Date = d.Date, EmployeeId = r.EmployeeId }).ToListAsync();
    }

    public async Task<bool> DecideVacationRequestAsync(
        int id, string newStatus, int accountantUserAccountId, DateTime processedAt, string? reason)
    {
        var rows = await db.GetTable<VacationRequest>()
            .Where(r => r.VacationRequestId == id && r.RequestStatus == RequestStatuses.Pending)
            .Set(r => r.RequestStatus, newStatus)
            .Set(r => r.ProcessedByUserAccountId, (int?)accountantUserAccountId)
            .Set(r => r.ProcessedAt, (DateTime?)processedAt)
            .Set(r => r.RejectionReason, reason)
            .UpdateAsync();

        return rows == 1;
    }

    public async Task<bool> DecideCancellationAsync(
        int cancellationId, int requestId, bool approve, int accountantUserAccountId, DateTime processedAt, string? reason)
    {
        var cancellationStatus = approve ? RequestStatuses.Approved : RequestStatuses.Rejected;
        var requestStatus = approve ? RequestStatuses.Cancelled : RequestStatuses.Approved;

        using var transaction = await db.BeginTransactionAsync();

        var cancellationRows = await db.GetTable<VacationCancellationRequest>()
            .Where(c => c.VacationCancellationRequestId == cancellationId && c.Status == RequestStatuses.Pending)
            .Set(c => c.Status, cancellationStatus)
            .Set(c => c.ProcessedByUserAccountId, (int?)accountantUserAccountId)
            .Set(c => c.ProcessedAt, (DateTime?)processedAt)
            .Set(c => c.RejectionReason, reason)
            .UpdateAsync();

        if (cancellationRows != 1) return false;

        var requestRows = await db.GetTable<VacationRequest>()
            .Where(r => r.VacationRequestId == requestId && r.RequestStatus == RequestStatuses.CancellationRequested)
            .Set(r => r.RequestStatus, requestStatus)
            .UpdateAsync();

        if (requestRows != 1) return false;

        await transaction.CommitAsync();
        return true;
    }

    public async Task<bool> RejectTransferAsync(int id, int accountantUserAccountId, DateTime processedAt, string reason)
    {
        var rows = await db.GetTable<VacationTransferRequest>()
            .Where(t => t.VacationTransferRequestId == id && t.Status == RequestStatuses.Pending)
            .Set(t => t.Status, RequestStatuses.Rejected)
            .Set(t => t.ProcessedByUserAccountId, (int?)accountantUserAccountId)
            .Set(t => t.ProcessedAt, (DateTime?)processedAt)
            .Set(t => t.RejectionReason, reason)
            .UpdateAsync();

        return rows == 1;
    }

    public async Task<bool> ApproveTransferAsync(
        VacationTransferRequest transfer, int accountantUserAccountId, DateTime processedAt, DateOnly today)
    {
        var hours = transfer.Hours;
        var fromId = transfer.FromVacationBalanceId;
        var toId = transfer.ToVacationBalanceId;
        var transferId = transfer.VacationTransferRequestId;

        using var transaction = await db.BeginTransactionAsync();

        var statusRows = await db.GetTable<VacationTransferRequest>()
            .Where(t => t.VacationTransferRequestId == transferId && t.Status == RequestStatuses.Pending)
            .Set(t => t.Status, RequestStatuses.Approved)
            .Set(t => t.ProcessedByUserAccountId, (int?)accountantUserAccountId)
            .Set(t => t.ProcessedAt, (DateTime?)processedAt)
            .UpdateAsync();

        if (statusRows != 1) return false;

        var fromRows = await db.GetTable<VacationBalance>()
            .Where(b => b.VacationBalanceId == fromId
                        && b.EarnedHours + b.TransferredHours - b.UsedHours >= hours)
            .Set(b => b.TransferredHours, b => b.TransferredHours - hours)
            .UpdateAsync();

        if (fromRows != 1) return false;

        var toRows = await db.GetTable<VacationBalance>()
            .Where(b => b.VacationBalanceId == toId)
            .Set(b => b.TransferredHours, b => b.TransferredHours + hours)
            .UpdateAsync();

        if (toRows != 1) return false;

        await db.InsertAsync(new VacationTransaction
        {
            EmployeeId = transfer.EmployeeId,
            VacationBalanceId = fromId,
            TransactionType = VacationTransactionTypes.TransferOut,
            Hours = -hours,
            TransactionDate = today
        });

        await db.InsertAsync(new VacationTransaction
        {
            EmployeeId = transfer.EmployeeId,
            VacationBalanceId = toId,
            TransactionType = VacationTransactionTypes.TransferIn,
            Hours = hours,
            TransactionDate = today
        });

        await transaction.CommitAsync();
        return true;
    }
}