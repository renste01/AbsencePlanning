using Infra.Dtos;
using Infra.Entities;
using Service.VacationBalances;
using Service.VacationRequests;
using Service.WorkSchedules;

namespace Service.Approvals;

public class ApprovalAssessment
{
    public decimal? BalanceBeforeHours { get; set; }
    public decimal? BalanceAfterHours { get; set; }
    public List<ApprovalWarningDto> Warnings { get; set; } = new();
    public bool CanApprove => Warnings.All(w => !w.Blocking);
}

public static class ApprovalAssessor
{
    public static int PeakAbsentColleagues(IEnumerable<ColleagueAbsence> absences)
    {
        return absences
            .GroupBy(a => a.Date)
            .Select(g => g.Select(a => a.EmployeeId).Distinct().Count())
            .DefaultIfEmpty(0)
            .Max();
    }

    public static ApprovalAssessment AssessVacation(
        VacationRequest request,
        int dayCount,
        DateOnly today,
        IReadOnlyList<VacationBalance> balances,
        IReadOnlyList<PlannedVacationDay> reservedDays,
        IReadOnlyList<HolidayRule> rules,
        IReadOnlyList<EmployeeSchedule> schedules)
    {
        var assessment = new ApprovalAssessment();

        var reservedByOthers = reservedDays
            .Where(d => d.VacationRequestId != request.VacationRequestId)
            .ToList();

        var before = VacationBalanceCalculator.ProjectedAvailableHours(
            request.HolidayType, today, request.StartDate, balances, reservedByOthers, rules, schedules);
        var after = before - request.RequestedHours;
        var maxDebt = DebtLimit(schedules, request.StartDate, today);

        assessment.BalanceBeforeHours = Round(before);
        assessment.BalanceAfterHours = Round(after);

        if (after < -maxDebt)
            AddWarning(assessment, VacationRequestIssueCodes.ExceedsMaxDebt, true,
                $"Approving would exceed the maximum holiday debt of {Round(maxDebt):0.00} hours.");

        var isMain = VacationRequestEvaluator.IsMainHoliday(dayCount, request.StartDate, request.EndDate);
        var noticeMonths = VacationRequestEvaluator.NoticeMonthsFor(request.HolidayType, isMain);
        var submitted = DateOnly.FromDateTime(request.RequestedAt);

        if (noticeMonths > 0 && request.StartDate < submitted.AddMonths(noticeMonths))
            AddWarning(assessment, VacationRequestIssueCodes.NoticeTooShort, false,
                $"The request was submitted less than {noticeMonths} month(s) before the start date.");

        if (request.StartDate < today)
            AddWarning(assessment, VacationRequestIssueCodes.StartInPast, false,
                "The start date has already passed.");

        return assessment;
    }

    public static ApprovalAssessment AssessCancellation(
        VacationRequest request,
        DateOnly today,
        IReadOnlyList<VacationBalance> balances,
        IReadOnlyList<PlannedVacationDay> reservedDays,
        IReadOnlyList<HolidayRule> rules,
        IReadOnlyList<EmployeeSchedule> schedules)
    {
        var assessment = new ApprovalAssessment();

        var before = VacationBalanceCalculator.ProjectedAvailableHours(
            request.HolidayType, today, request.StartDate, balances, reservedDays, rules, schedules);

        assessment.BalanceBeforeHours = Round(before);
        assessment.BalanceAfterHours = Round(before + request.RequestedHours);

        if (request.StartDate < today)
            AddWarning(assessment, VacationRequestIssueCodes.StartInPast, false,
                "The holiday has already started or passed.");

        return assessment;
    }

    public static ApprovalAssessment AssessTransfer(
        VacationTransferRequest transfer,
        DateOnly today,
        IReadOnlyList<VacationBalance> balances,
        IReadOnlyList<PlannedVacationDay> reservedDays,
        IReadOnlyList<EmployeeSchedule> schedules)
    {
        var assessment = new ApprovalAssessment();

        if (transfer.Hours <= 0 || transfer.Hours != Math.Round(transfer.Hours, 2))
        {
            AddWarning(assessment, ApprovalIssueCodes.TransferHoursInvalid, true,
                "Transferred hours must be greater than zero and have at most two decimal places.");
            return assessment;
        }

        var from = balances.FirstOrDefault(b => b.VacationBalanceId == transfer.FromVacationBalanceId);
        var to = balances.FirstOrDefault(b => b.VacationBalanceId == transfer.ToVacationBalanceId);

        if (from is null || to is null)
        {
            AddWarning(assessment, ApprovalIssueCodes.BalanceNotFound, true,
                "One of the balances does not belong to the employee.");
            return assessment;
        }

        if (from.HolidayType != to.HolidayType)
            AddWarning(assessment, ApprovalIssueCodes.TransferTypeMismatch, true,
                "Hours can only be transferred within the same holiday account.");

        if (to.PeriodStartDate <= from.PeriodStartDate)
            AddWarning(assessment, ApprovalIssueCodes.TransferNotForward, true,
                "Hours can only be transferred to a later period.");

        var weeklyHours = WorkScheduleCalculator.WeeklyHours(schedules, today);
        if (transfer.Hours > weeklyHours)
            AddWarning(assessment, ApprovalIssueCodes.TransferExceedsOneWeek, true,
                $"At most one week ({Round(weeklyHours):0.00} hours) can be transferred.");

        var period = VacationBalanceCalculator
            .BuildBalance(transfer.EmployeeId, today, balances, reservedDays)
            .Accounts
            .SelectMany(a => a.Periods)
            .First(p => p.VacationBalanceId == from.VacationBalanceId);

        assessment.BalanceBeforeHours = period.RemainingHours;
        assessment.BalanceAfterHours = Round(period.RemainingHours - transfer.Hours);

        if (transfer.Hours > period.RemainingHours)
            AddWarning(assessment, ApprovalIssueCodes.InsufficientBalance, true,
                "The period does not have enough unplanned hours left to transfer.");

        return assessment;
    }

    private static decimal DebtLimit(IReadOnlyList<EmployeeSchedule> schedules, DateOnly start, DateOnly today)
    {
        var weekly = WorkScheduleCalculator.WeeklyHours(schedules, start);
        return weekly > 0 ? weekly : WorkScheduleCalculator.WeeklyHours(schedules, today);
    }

    private static void AddWarning(ApprovalAssessment assessment, string code, bool blocking, string message)
    {
        assessment.Warnings.Add(new ApprovalWarningDto { Code = code, Blocking = blocking, Message = message });
    }

    private static decimal Round(decimal value)
    {
        return Math.Round(value, 2, MidpointRounding.AwayFromZero);
    }
}