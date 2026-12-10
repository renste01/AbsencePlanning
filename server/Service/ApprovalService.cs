using Infra;
using Infra.Dtos;
using Infra.Entities;

namespace Service;

public class ApprovalService(
    ApprovalRepository approvals,
    VacationRequestRepository requests,
    VacationBalanceRepository balances,
    TimeProvider timeProvider,
    NotificationService notifications)
{
    public const int ListLimit = 200;
    public const int MaxReasonLength = 500;

    private sealed class EmployeeContext
    {
        public List<VacationBalance> Balances { get; init; } = new();
        public List<EmployeeSchedule> Schedules { get; init; } = new();
        public List<PlannedVacationDay> Reserved { get; init; } = new();
    }

    public DateOnly Today()
    {
        return DateOnly.FromDateTime(timeProvider.GetLocalNow().DateTime);
    }
    
    
    public async Task<ApprovalResult<List<ApprovalItemDto>>> GetItemsAsync(
        int accountantUserAccountId, string view, string? kind)
    {
        if (!await IsAccountantAsync(accountantUserAccountId))
            return ApprovalResult<List<ApprovalItemDto>>.Forbidden();

        var pending = view == ApprovalViews.Pending;
        var today = Today();
        var includeAll = string.IsNullOrEmpty(kind);

        var vacationRequests = includeAll || kind == ApprovalKinds.Vacation
            ? await approvals.GetVacationRequestsAsync(pending, ListLimit)
            : new List<VacationRequest>();
        var cancellations = includeAll || kind == ApprovalKinds.Cancellation
            ? await approvals.GetCancellationsAsync(pending, ListLimit)
            : new List<CancellationWithRequest>();
        var transfers = includeAll || kind == ApprovalKinds.Transfer
            ? await approvals.GetTransfersAsync(pending, ListLimit)
            : new List<VacationTransferRequest>();

        var employeeIds = vacationRequests.Select(r => r.EmployeeId)
            .Concat(cancellations.Select(c => c.Request.EmployeeId))
            .Concat(transfers.Select(t => t.EmployeeId))
            .Distinct()
            .ToList();

        var infos = await approvals.GetEmployeeInfosAsync(employeeIds);
        
        //Checks what accounts to look up for the audit log
        var approverIds = vacationRequests
            .Where(r => r.ProcessedByUserAccountId.HasValue)
            .Select(r => r.ProcessedByUserAccountId!.Value)
            .Distinct()
            .ToList();

        var approvers = approverIds.Count > 0
            ? await approvals.GetAccountsByIdsAsync(approverIds)
            : new Dictionary<int, UserAccount>();
        //

        var requestIds = vacationRequests.Select(r => r.VacationRequestId)
            .Concat(cancellations.Select(c => c.Request.VacationRequestId))
            .Distinct()
            .ToList();

        var dayCounts = await approvals.GetDayCountsAsync(requestIds);
        var rules = await balances.GetHolidayRulesAsync();
        var contexts = new Dictionary<int, EmployeeContext>();
        var items = new List<ApprovalItemDto>();
        
        

        async Task<EmployeeContext> ContextFor(int employeeId)
        {
            if (!contexts.TryGetValue(employeeId, out var context))
            {
                context = new EmployeeContext
                {
                    Balances = await balances.GetBalancesAsync(employeeId),
                    Schedules = await balances.GetSchedulesAsync(employeeId),
                    Reserved = await requests.GetReservedDaysAsync(employeeId, today)
                };
                contexts[employeeId] = context;
            }

            return context;
        }

        foreach (var request in vacationRequests)
        {
            var info = infos.GetValueOrDefault(request.EmployeeId);
            var dayCount = dayCounts.GetValueOrDefault(request.VacationRequestId);

            var item = new ApprovalItemDto
            {
                Kind = ApprovalKinds.Vacation,
                Id = request.VacationRequestId,
                EmployeeId = request.EmployeeId,
                EmployeeName = info?.Name ?? string.Empty,
                EmployeeEmail = info?.Email ?? string.Empty,
                HolidayType = request.HolidayType,
                StartDate = request.StartDate,
                EndDate = request.EndDate,
                Days = dayCount,
                Hours = request.RequestedHours,
                SubmittedAt = request.RequestedAt,
                Status = request.RequestStatus,
                RejectionReason = request.RejectionReason,
                ProcessedAt = request.ProcessedAt
            };

            //Attaches found data to the audit log
            if (request.ProcessedByUserAccountId.HasValue
                && approvers.TryGetValue(request.ProcessedByUserAccountId.Value, out var approver))
            {
                item.ApprovedByUserAccountId = approver.UserAccountId;
                item.ApprovedByName = approver.UserName;
            }
            //
            
            if (pending)
            {
                var context = await ContextFor(request.EmployeeId);
                var assessment = ApprovalAssessor.AssessVacation(
                    request, dayCount, today, context.Balances, context.Reserved, rules, context.Schedules);
                Apply(item, assessment);
                item.AbsentColleagues = await AbsentColleaguesAsync(request.EmployeeId, request.StartDate, request.EndDate);
            }

            items.Add(item);
        }

        foreach (var pair in cancellations)
        {
            var request = pair.Request;
            var info = infos.GetValueOrDefault(request.EmployeeId);

            var item = new ApprovalItemDto
            {
                Kind = ApprovalKinds.Cancellation,
                Id = pair.Cancellation.VacationCancellationRequestId,
                EmployeeId = request.EmployeeId,
                EmployeeName = info?.Name ?? string.Empty,
                EmployeeEmail = info?.Email ?? string.Empty,
                HolidayType = request.HolidayType,
                StartDate = request.StartDate,
                EndDate = request.EndDate,
                Days = dayCounts.GetValueOrDefault(request.VacationRequestId),
                Hours = request.RequestedHours,
                SubmittedAt = pair.Cancellation.RequestedAt,
                Status = pair.Cancellation.Status,
                RejectionReason = pair.Cancellation.RejectionReason,
                ProcessedAt = pair.Cancellation.ProcessedAt
            };

            if (pending)
            {
                var context = await ContextFor(request.EmployeeId);
                var assessment = ApprovalAssessor.AssessCancellation(
                    request, today, context.Balances, context.Reserved, rules, context.Schedules);
                Apply(item, assessment);
                item.AbsentColleagues = await AbsentColleaguesAsync(request.EmployeeId, request.StartDate, request.EndDate);
            }

            items.Add(item);
        }

        foreach (var transfer in transfers)
        {
            var info = infos.GetValueOrDefault(transfer.EmployeeId);
            var context = await ContextFor(transfer.EmployeeId);
            var weekly = WorkScheduleCalculator.WeeklyHours(context.Schedules, today);
            var dayHours = weekly / 5m;

            var item = new ApprovalItemDto
            {
                Kind = ApprovalKinds.Transfer,
                Id = transfer.VacationTransferRequestId,
                EmployeeId = transfer.EmployeeId,
                EmployeeName = info?.Name ?? string.Empty,
                EmployeeEmail = info?.Email ?? string.Empty,
                HolidayType = context.Balances
                    .FirstOrDefault(b => b.VacationBalanceId == transfer.FromVacationBalanceId)?.HolidayType
                    ?? string.Empty,
                Days = dayHours > 0 ? (int)Math.Round(transfer.Hours / dayHours) : 0,
                Hours = transfer.Hours,
                SubmittedAt = transfer.RequestedAt,
                Status = transfer.Status,
                RejectionReason = transfer.RejectionReason,
                ProcessedAt = transfer.ProcessedAt
            };

            if (pending)
            {
                var assessment = ApprovalAssessor.AssessTransfer(
                    transfer, today, context.Balances, context.Reserved, context.Schedules);
                Apply(item, assessment);
            }

            items.Add(item);
        }

        var ordered = pending
            ? items.OrderBy(i => i.SubmittedAt).ToList()
            : items.OrderByDescending(i => i.ProcessedAt).ToList();

        return ApprovalResult<List<ApprovalItemDto>>.Ok(ordered);
    }

    public async Task<ApprovalResult<ApprovalResultDto>> ApproveAsync(int accountantUserAccountId, string kind, int id)
    {
        if (!await IsAccountantAsync(accountantUserAccountId))
            return ApprovalResult<ApprovalResultDto>.Forbidden();

        var today = Today();
        var now = timeProvider.GetUtcNow().UtcDateTime;

        if (kind == ApprovalKinds.Vacation)
        {
            var request = await approvals.GetVacationRequestAsync(id);
            if (request is null) return ApprovalResult<ApprovalResultDto>.NotFound();
            if (request.RequestStatus != RequestStatuses.Pending) return AlreadyProcessed();

            var context = await LoadContextAsync(request.EmployeeId, today);
            var rules = await balances.GetHolidayRulesAsync();
            var dayCount = (await approvals.GetDayCountsAsync(new List<int> { id })).GetValueOrDefault(id);

            var assessment = ApprovalAssessor.AssessVacation(
                request, dayCount, today, context.Balances, context.Reserved, rules, context.Schedules);

            if (!assessment.CanApprove) return Blocked(assessment);

            var decided = await approvals.DecideVacationRequestAsync(
                id, RequestStatuses.Approved, accountantUserAccountId, now, null);

            if (decided)
            {
                // Notify the employee their vacation request was approved
                var userAccountId = await UserAccountIdForEmployeeAsync(request.EmployeeId);
                if (userAccountId is not null)
                {
                    await notifications.CreateAsync(
                        userAccountId.Value,
                        NotificationTypes.VacationDecision,
                        "Din ferieanmodning er blevet godkendt.");
                }
            }
            
            
            return decided ? Done(kind, id, RequestStatuses.Approved, now) : AlreadyProcessed();
        }

        if (kind == ApprovalKinds.Cancellation)
        {
            var pair = await approvals.GetCancellationAsync(id);
            if (pair is null) return ApprovalResult<ApprovalResultDto>.NotFound();

            if (pair.Cancellation.Status != RequestStatuses.Pending
                || pair.Request.RequestStatus != RequestStatuses.CancellationRequested)
                return AlreadyProcessed();

            var decided = await approvals.DecideCancellationAsync(
                id, pair.Request.VacationRequestId, true, accountantUserAccountId, now, null);

            return decided ? Done(kind, id, RequestStatuses.Approved, now) : AlreadyProcessed();
        }

        if (kind == ApprovalKinds.Transfer)
        {
            var transfer = await approvals.GetTransferAsync(id);
            if (transfer is null) return ApprovalResult<ApprovalResultDto>.NotFound();
            if (transfer.Status != RequestStatuses.Pending) return AlreadyProcessed();

            var context = await LoadContextAsync(transfer.EmployeeId, today);
            var assessment = ApprovalAssessor.AssessTransfer(
                transfer, today, context.Balances, context.Reserved, context.Schedules);

            if (!assessment.CanApprove) return Blocked(assessment);

            var decided = await approvals.ApproveTransferAsync(transfer, accountantUserAccountId, now, today);

            return decided ? Done(kind, id, RequestStatuses.Approved, now) : AlreadyProcessed();
        }

        return ApprovalResult<ApprovalResultDto>.NotFound();
    }

    public async Task<ApprovalResult<ApprovalResultDto>> RejectAsync(
        int accountantUserAccountId, string kind, int id, string reason)
    {
        if (!await IsAccountantAsync(accountantUserAccountId))
            return ApprovalResult<ApprovalResultDto>.Forbidden();

        var trimmed = (reason ?? string.Empty).Trim();

        if (trimmed.Length == 0)
            return Invalid(ApprovalIssueCodes.ReasonRequired, "A reason is required when rejecting a request.");

        if (trimmed.Length > MaxReasonLength)
            return Invalid(ApprovalIssueCodes.ReasonTooLong, $"The reason can be at most {MaxReasonLength} characters.");

        var now = timeProvider.GetUtcNow().UtcDateTime;

        if (kind == ApprovalKinds.Vacation)
        {
            var request = await approvals.GetVacationRequestAsync(id);
            if (request is null) return ApprovalResult<ApprovalResultDto>.NotFound();
            if (request.RequestStatus != RequestStatuses.Pending) return AlreadyProcessed();

            var decided = await approvals.DecideVacationRequestAsync(
                id, RequestStatuses.Rejected, accountantUserAccountId, now, trimmed);

            if (decided)
            {
                // Notify the employee their vacation request was denied, including the given reason
                var userAccountId = await UserAccountIdForEmployeeAsync(request.EmployeeId);
                if (userAccountId is not null)
                {
                    await notifications.CreateAsync(
                        userAccountId.Value,
                        NotificationTypes.VacationDecision,
                        $"Din ferieanmodning er blevet afvist: {trimmed}");
                }
            }
            
            return decided ? Done(kind, id, RequestStatuses.Rejected, now) : AlreadyProcessed();
        }

        if (kind == ApprovalKinds.Cancellation)
        {
            var pair = await approvals.GetCancellationAsync(id);
            if (pair is null) return ApprovalResult<ApprovalResultDto>.NotFound();

            if (pair.Cancellation.Status != RequestStatuses.Pending
                || pair.Request.RequestStatus != RequestStatuses.CancellationRequested)
                return AlreadyProcessed();

            var decided = await approvals.DecideCancellationAsync(
                id, pair.Request.VacationRequestId, false, accountantUserAccountId, now, trimmed);

            return decided ? Done(kind, id, RequestStatuses.Rejected, now) : AlreadyProcessed();
        }

        if (kind == ApprovalKinds.Transfer)
        {
            var transfer = await approvals.GetTransferAsync(id);
            if (transfer is null) return ApprovalResult<ApprovalResultDto>.NotFound();
            if (transfer.Status != RequestStatuses.Pending) return AlreadyProcessed();

            var decided = await approvals.RejectTransferAsync(id, accountantUserAccountId, now, trimmed);

            return decided ? Done(kind, id, RequestStatuses.Rejected, now) : AlreadyProcessed();
        }

        return ApprovalResult<ApprovalResultDto>.NotFound();
    }

    private async Task<bool> IsAccountantAsync(int userAccountId)
    {
        var account = await approvals.GetAccountAsync(userAccountId);
        return account is not null && account.RoleName == Roles.Accountant;
    }

    private async Task<EmployeeContext> LoadContextAsync(int employeeId, DateOnly today)
    {
        return new EmployeeContext
        {
            Balances = await balances.GetBalancesAsync(employeeId),
            Schedules = await balances.GetSchedulesAsync(employeeId),
            Reserved = await requests.GetReservedDaysAsync(employeeId, today)
        };
    }
    
    //helper to get the useraccount for the employee
    private async Task<int?> UserAccountIdForEmployeeAsync(int employeeId)
    {
        var account = await approvals.GetAccountByEmployeeIdAsync(employeeId);
        return account?.UserAccountId;
    }

    private async Task<int> AbsentColleaguesAsync(int employeeId, DateOnly start, DateOnly end)
    {
        var absences = await approvals.GetColleagueAbsenceAsync(employeeId, start, end);
        return ApprovalAssessor.PeakAbsentColleagues(absences);
    }

    private static void Apply(ApprovalItemDto item, ApprovalAssessment assessment)
    {
        item.BalanceBeforeHours = assessment.BalanceBeforeHours;
        item.BalanceAfterHours = assessment.BalanceAfterHours;
        item.Warnings = assessment.Warnings;
    }

    private static ApprovalResult<ApprovalResultDto> Done(string kind, int id, string status, DateTime processedAt)
    {
        return ApprovalResult<ApprovalResultDto>.Ok(new ApprovalResultDto
        {
            Kind = kind,
            Id = id,
            Status = status,
            ProcessedAt = processedAt
        });
    }

    private static ApprovalResult<ApprovalResultDto> AlreadyProcessed()
    {
        return ApprovalResult<ApprovalResultDto>.Conflict("The request has already been processed or changed.");
    }

    private static ApprovalResult<ApprovalResultDto> Blocked(ApprovalAssessment assessment)
    {
        return ApprovalResult<ApprovalResultDto>.Invalid(assessment.Warnings.Where(w => w.Blocking).ToList());
    }

    private static ApprovalResult<ApprovalResultDto> Invalid(string code, string message)
    {
        return ApprovalResult<ApprovalResultDto>.Invalid(new List<ApprovalWarningDto>
        {
            new() { Code = code, Message = message, Blocking = true }
        });
    }
}