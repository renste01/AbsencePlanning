using Infra;
using Infra.Dtos;
using Infra.Entities;
using Infra.Repositories;
using Service.Approvals;

namespace Service.VacationBalances;

public class VacationBalanceService(VacationBalanceRepository repository, TimeProvider timeProvider)
{
    public DateOnly Today()
    {
        return DateOnly.FromDateTime(timeProvider.GetLocalNow().DateTime);
    }

    public async Task<VacationBalanceDto?> GetBalanceAsync(int employeeId)
    {
        if (!await repository.EmployeeExistsAsync(employeeId)) return null;

        var today = Today();
        var balances = await repository.GetBalancesAsync(employeeId);
        var plannedDays = await repository.GetPlannedDaysAsync(employeeId, today);

        return VacationBalanceCalculator.BuildBalance(employeeId, today, balances, plannedDays);
    }

    public async Task<VacationProjectionDto?> GetProjectionAsync(int employeeId, DateOnly date)
    {
        if (!await repository.EmployeeExistsAsync(employeeId)) return null;

        var today = Today();
        var balances = await repository.GetBalancesAsync(employeeId);
        var plannedDays = await repository.GetPlannedDaysAsync(employeeId, today);
        var rules = await repository.GetHolidayRulesAsync();
        var schedules = await repository.GetSchedulesAsync(employeeId);

        return VacationBalanceCalculator.BuildProjection(employeeId, today, date, balances, plannedDays, rules, schedules);
    }

    public Task<List<VacationTransferRequestDto>> GetMyTransfersAsync(int employeeId)
    {
        return repository.GetTransferRequestsAsync(employeeId);
    }

    public async Task<VacationTransferCreateResult> RequestTransferAsync(
        int employeeId, CreateVacationTransferDto request)
    {
        if (!await repository.EmployeeExistsAsync(employeeId))
            return new VacationTransferCreateResult { EmployeeNotFound = true };

        var today = Today();
        var balances = await repository.GetBalancesAsync(employeeId);
        var schedules = await repository.GetSchedulesAsync(employeeId);
        var plannedDays = await repository.GetPlannedDaysAsync(employeeId, today);
        var transfer = new VacationTransferRequest
        {
            EmployeeId = employeeId,
            FromVacationBalanceId = request.FromVacationBalanceId,
            ToVacationBalanceId = request.ToVacationBalanceId,
            Hours = request.Hours,
            Status = RequestStatuses.Pending,
            RequestedAt = timeProvider.GetUtcNow().UtcDateTime
        };

        var assessment = ApprovalAssessor.AssessTransfer(
            transfer, today, balances, plannedDays, schedules);

        if (!assessment.CanApprove)
            return new VacationTransferCreateResult { Issues = assessment.Warnings };

        var from = balances.First(b => b.VacationBalanceId == transfer.FromVacationBalanceId);
        var to = balances.First(b => b.VacationBalanceId == transfer.ToVacationBalanceId);
        transfer.VacationTransferRequestId = await repository.InsertTransferRequestAsync(transfer);

        return new VacationTransferCreateResult
        {
            Request = new VacationTransferRequestDto
            {
                VacationTransferRequestId = transfer.VacationTransferRequestId,
                HolidayType = from.HolidayType,
                FromVacationBalanceId = from.VacationBalanceId,
                FromPeriodStart = from.PeriodStartDate,
                ToVacationBalanceId = to.VacationBalanceId,
                ToPeriodStart = to.PeriodStartDate,
                Hours = transfer.Hours,
                Status = transfer.Status,
                RequestedAt = transfer.RequestedAt
            }
        };
    }
}