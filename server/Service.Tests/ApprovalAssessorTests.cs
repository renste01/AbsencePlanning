using Infra.Dtos;
using Infra.Entities;
using Service.Approvals;
using Service.VacationRequests;
using Xunit;

namespace Service.Tests;

public class ApprovalAssessorTests
{
    private static VacationRequest Request(
        int id, DateOnly start, DateOnly end, decimal hours, DateTime? requestedAt = null, string type = HolidayTypes.Weeks1To5) => new()
    {
        VacationRequestId = id,
        EmployeeId = 1,
        StartDate = start,
        EndDate = end,
        HolidayType = type,
        RequestedHours = hours,
        RequestStatus = RequestStatuses.Pending,
        RequestedAt = requestedAt ?? new DateTime(2026, 11, 10, 9, 0, 0, DateTimeKind.Utc)
    };

    private static PlannedVacationDay Reserved(int requestId, DateOnly date, decimal hours) => new()
    {
        VacationRequestId = requestId,
        HolidayType = HolidayTypes.Weeks1To5,
        Date = date,
        Hours = hours
    };

    private static List<VacationBalance> SingleBalance(decimal earned) => new()
    {
        TestData.Balance(1, HolidayTypes.Weeks1To5, new DateOnly(2026, 9, 1), new DateOnly(2027, 8, 31), earned)
    };

    private static VacationTransferRequest Transfer(decimal hours, int from = 1, int to = 2) => new()
    {
        VacationTransferRequestId = 1,
        EmployeeId = 1,
        FromVacationBalanceId = from,
        ToVacationBalanceId = to,
        Hours = hours,
        Status = RequestStatuses.Pending,
        RequestedAt = new DateTime(2026, 11, 10, 9, 0, 0, DateTimeKind.Utc)
    };

    private static List<VacationBalance> TransferBalances(decimal earnedFrom = 200m) => new()
    {
        TestData.Balance(1, HolidayTypes.Weeks1To5, new DateOnly(2025, 9, 1), new DateOnly(2026, 8, 31), earnedFrom),
        TestData.Balance(2, HolidayTypes.Weeks1To5, new DateOnly(2026, 9, 1), new DateOnly(2027, 8, 31), 0m)
    };

    [Fact]
    public void PeakAbsentColleagues_TakesTheBusiestDay()
    {
        var absences = new List<ColleagueAbsence>
        {
            new() { Date = new DateOnly(2027, 2, 15), EmployeeId = 2 },
            new() { Date = new DateOnly(2027, 2, 15), EmployeeId = 3 },
            new() { Date = new DateOnly(2027, 2, 16), EmployeeId = 2 },
            new() { Date = new DateOnly(2027, 2, 16), EmployeeId = 3 },
            new() { Date = new DateOnly(2027, 2, 16), EmployeeId = 4 }
        };

        Assert.Equal(3, ApprovalAssessor.PeakAbsentColleagues(absences));
    }

    [Fact]
    public void PeakAbsentColleagues_CountsAnEmployeeOncePerDay()
    {
        var absences = new List<ColleagueAbsence>
        {
            new() { Date = new DateOnly(2027, 2, 15), EmployeeId = 2 },
            new() { Date = new DateOnly(2027, 2, 15), EmployeeId = 2 }
        };

        Assert.Equal(1, ApprovalAssessor.PeakAbsentColleagues(absences));
    }

    [Fact]
    public void PeakAbsentColleagues_NoAbsences_IsZero()
    {
        Assert.Equal(0, ApprovalAssessor.PeakAbsentColleagues(new List<ColleagueAbsence>()));
    }

    [Fact]
    public void AssessVacation_WithinBalance_HasNoWarningsAndCanBeApproved()
    {
        var request = Request(5, new DateOnly(2027, 2, 15), new DateOnly(2027, 2, 19), 37m);

        var result = ApprovalAssessor.AssessVacation(
            request, 5, TestData.Today, TestData.DefaultBalances(), new List<PlannedVacationDay>(),
            new List<HolidayRule>(), TestData.FullTimeSchedules());

        Assert.Equal(67.28m, result.BalanceBeforeHours);
        Assert.Equal(30.28m, result.BalanceAfterHours);
        Assert.Empty(result.Warnings);
        Assert.True(result.CanApprove);
    }

    [Fact]
    public void AssessVacation_IgnoresTheRequestsOwnReservedDays()
    {
        var request = Request(5, new DateOnly(2027, 2, 15), new DateOnly(2027, 2, 19), 37m);
        var reserved = new List<PlannedVacationDay>
        {
            Reserved(5, new DateOnly(2027, 2, 15), 7.5m),
            Reserved(5, new DateOnly(2027, 2, 16), 7.5m)
        };

        var result = ApprovalAssessor.AssessVacation(
            request, 5, TestData.Today, TestData.DefaultBalances(), reserved,
            new List<HolidayRule>(), TestData.FullTimeSchedules());

        Assert.Equal(67.28m, result.BalanceBeforeHours);
    }

    [Fact]
    public void AssessVacation_CountsOtherRequestsReservedDays()
    {
        var request = Request(5, new DateOnly(2027, 2, 15), new DateOnly(2027, 2, 19), 37m);
        var reserved = new List<PlannedVacationDay>
        {
            Reserved(6, new DateOnly(2027, 5, 3), 20m)
        };

        var result = ApprovalAssessor.AssessVacation(
            request, 5, TestData.Today, TestData.DefaultBalances(), reserved,
            new List<HolidayRule>(), TestData.FullTimeSchedules());

        Assert.Equal(47.28m, result.BalanceBeforeHours);
    }

    [Fact]
    public void AssessVacation_BeyondTheDebtLimit_BlocksApproval()
    {
        var request = Request(5, new DateOnly(2027, 2, 15), new DateOnly(2027, 3, 5), 111m);

        var result = ApprovalAssessor.AssessVacation(
            request, 15, TestData.Today, SingleBalance(10m), new List<PlannedVacationDay>(),
            new List<HolidayRule>(), TestData.FullTimeSchedules());

        Assert.False(result.CanApprove);
        Assert.True(result.Warnings.Any(w => w.Code == VacationRequestIssueCodes.ExceedsMaxDebt && w.Blocking));
    }

    [Fact]
    public void AssessVacation_DebtWithinOneWeek_CanBeApproved()
    {
        var request = Request(5, new DateOnly(2027, 2, 15), new DateOnly(2027, 2, 19), 37m);

        var result = ApprovalAssessor.AssessVacation(
            request, 5, TestData.Today, SingleBalance(10m), new List<PlannedVacationDay>(),
            new List<HolidayRule>(), TestData.FullTimeSchedules());

        Assert.Equal(-27m, result.BalanceAfterHours);
        Assert.True(result.CanApprove);
    }

    [Fact]
    public void AssessVacation_ShortNoticeIsJudgedOnTheSubmissionDate_AndDoesNotBlock()
    {
        var request = Request(
            5, new DateOnly(2026, 11, 25), new DateOnly(2026, 11, 27), 22.5m,
            new DateTime(2026, 11, 10, 9, 0, 0, DateTimeKind.Utc));

        var result = ApprovalAssessor.AssessVacation(
            request, 3, TestData.Today, TestData.DefaultBalances(), new List<PlannedVacationDay>(),
            new List<HolidayRule>(), TestData.FullTimeSchedules());

        var warning = result.Warnings.Single(w => w.Code == VacationRequestIssueCodes.NoticeTooShort);

        Assert.False(warning.Blocking);
        Assert.True(result.CanApprove);
    }

    [Fact]
    public void AssessVacation_EnoughNoticeAtSubmission_HasNoNoticeWarningEvenIfApprovedLate()
    {
        var request = Request(
            5, new DateOnly(2026, 11, 25), new DateOnly(2026, 11, 27), 22.5m,
            new DateTime(2026, 9, 1, 9, 0, 0, DateTimeKind.Utc));

        var result = ApprovalAssessor.AssessVacation(
            request, 3, TestData.Today, TestData.DefaultBalances(), new List<PlannedVacationDay>(),
            new List<HolidayRule>(), TestData.FullTimeSchedules());

        Assert.False(result.Warnings.Any(w => w.Code == VacationRequestIssueCodes.NoticeTooShort));
    }

    [Fact]
    public void AssessVacation_MainHolidayNeedsThreeMonthsAtSubmission()
    {
        var late = Request(
            5, new DateOnly(2027, 7, 5), new DateOnly(2027, 7, 23), 111m,
            new DateTime(2027, 5, 1, 9, 0, 0, DateTimeKind.Utc));
        var early = Request(
            6, new DateOnly(2027, 7, 5), new DateOnly(2027, 7, 23), 111m,
            new DateTime(2027, 3, 1, 9, 0, 0, DateTimeKind.Utc));

        var lateResult = ApprovalAssessor.AssessVacation(
            late, 15, TestData.Today, TestData.DefaultBalances(), new List<PlannedVacationDay>(),
            TestData.DefaultRules(), TestData.FullTimeSchedules());
        var earlyResult = ApprovalAssessor.AssessVacation(
            early, 15, TestData.Today, TestData.DefaultBalances(), new List<PlannedVacationDay>(),
            TestData.DefaultRules(), TestData.FullTimeSchedules());

        Assert.True(lateResult.Warnings.Any(w => w.Code == VacationRequestIssueCodes.NoticeTooShort));
        Assert.False(earlyResult.Warnings.Any(w => w.Code == VacationRequestIssueCodes.NoticeTooShort));
    }

    [Fact]
    public void AssessVacation_Week6_NeverHasANoticeWarning()
    {
        var request = Request(
            5, new DateOnly(2027, 6, 7), new DateOnly(2027, 6, 9), 22.5m,
            new DateTime(2027, 6, 1, 9, 0, 0, DateTimeKind.Utc), HolidayTypes.Week6);

        var result = ApprovalAssessor.AssessVacation(
            request, 3, new DateOnly(2027, 6, 1), TestData.DefaultBalances(), new List<PlannedVacationDay>(),
            new List<HolidayRule>(), TestData.FullTimeSchedules());

        Assert.False(result.Warnings.Any(w => w.Code == VacationRequestIssueCodes.NoticeTooShort));
    }

    [Fact]
    public void AssessVacation_StartDateAlreadyPassed_WarnsButDoesNotBlock()
    {
        var request = Request(5, new DateOnly(2026, 11, 16), new DateOnly(2026, 11, 18), 22.5m,
            new DateTime(2026, 9, 1, 9, 0, 0, DateTimeKind.Utc));

        var result = ApprovalAssessor.AssessVacation(
            request, 3, TestData.Today, TestData.DefaultBalances(), new List<PlannedVacationDay>(),
            new List<HolidayRule>(), TestData.FullTimeSchedules());

        Assert.True(result.Warnings.Any(w => w.Code == VacationRequestIssueCodes.StartInPast && !w.Blocking));
        Assert.True(result.CanApprove);
    }

    [Fact]
    public void AssessCancellation_FreesTheRequestedHours()
    {
        var request = Request(5, new DateOnly(2027, 2, 15), new DateOnly(2027, 2, 19), 20m);
        request.RequestStatus = RequestStatuses.CancellationRequested;
        var reserved = new List<PlannedVacationDay>
        {
            Reserved(5, new DateOnly(2027, 2, 15), 20m)
        };

        var result = ApprovalAssessor.AssessCancellation(
            request, TestData.Today, SingleBalance(40m), reserved, new List<HolidayRule>(), TestData.FullTimeSchedules());

        Assert.Equal(20m, result.BalanceBeforeHours);
        Assert.Equal(40m, result.BalanceAfterHours);
        Assert.True(result.CanApprove);
    }

    [Fact]
    public void AssessTransfer_OneWeekWithEnoughBalance_CanBeApproved()
    {
        var result = ApprovalAssessor.AssessTransfer(
            Transfer(37m), TestData.Today, TransferBalances(), new List<PlannedVacationDay>(), TestData.FullTimeSchedules());

        Assert.True(result.CanApprove);
        Assert.Equal(200m, result.BalanceBeforeHours);
        Assert.Equal(163m, result.BalanceAfterHours);
    }

    [Fact]
    public void AssessTransfer_MoreThanOneWeek_IsBlocked()
    {
        var result = ApprovalAssessor.AssessTransfer(
            Transfer(40m), TestData.Today, TransferBalances(), new List<PlannedVacationDay>(), TestData.FullTimeSchedules());

        Assert.False(result.CanApprove);
        Assert.True(result.Warnings.Any(w => w.Code == ApprovalIssueCodes.TransferExceedsOneWeek));
    }

    [Fact]
    public void AssessTransfer_NonPositiveHours_IsBlocked()
    {
        var result = ApprovalAssessor.AssessTransfer(
            Transfer(0m), TestData.Today, TransferBalances(), new List<PlannedVacationDay>(), TestData.FullTimeSchedules());

        Assert.False(result.CanApprove);
        Assert.Contains(result.Warnings, warning => warning.Code == ApprovalIssueCodes.TransferHoursInvalid);
    }

    [Fact]
    public void AssessTransfer_MoreThanTwoDecimalPlaces_IsBlocked()
    {
        var result = ApprovalAssessor.AssessTransfer(
            Transfer(1.234m), TestData.Today, TransferBalances(), new List<PlannedVacationDay>(), TestData.FullTimeSchedules());

        Assert.False(result.CanApprove);
        Assert.Contains(result.Warnings, warning => warning.Code == ApprovalIssueCodes.TransferHoursInvalid);
    }

    [Fact]
    public void AssessTransfer_PartTimeLimitIsTheEmployeesOwnWeek()
    {
        var schedules = new List<EmployeeSchedule>
        {
            TestData.Schedule(TestData.PartTimeSchedule(), new DateOnly(2020, 1, 1))
        };

        var within = ApprovalAssessor.AssessTransfer(
            Transfer(22.5m), TestData.Today, TransferBalances(), new List<PlannedVacationDay>(), schedules);
        var above = ApprovalAssessor.AssessTransfer(
            Transfer(30m), TestData.Today, TransferBalances(), new List<PlannedVacationDay>(), schedules);

        Assert.True(within.CanApprove);
        Assert.False(above.CanApprove);
    }

    [Fact]
    public void AssessTransfer_MoreThanTheUnplannedBalance_IsBlocked()
    {
        var result = ApprovalAssessor.AssessTransfer(
            Transfer(37m), TestData.Today, TransferBalances(20m), new List<PlannedVacationDay>(), TestData.FullTimeSchedules());

        Assert.False(result.CanApprove);
        Assert.True(result.Warnings.Any(w => w.Code == ApprovalIssueCodes.InsufficientBalance));
    }

    [Fact]
    public void AssessTransfer_PlannedHoursAreNotAvailableToTransfer()
    {
        var reserved = new List<PlannedVacationDay>
        {
            Reserved(9, new DateOnly(2027, 2, 15), 30m)
        };

        var result = ApprovalAssessor.AssessTransfer(
            Transfer(37m), TestData.Today, TransferBalances(50m), reserved, TestData.FullTimeSchedules());

        Assert.Equal(20m, result.BalanceBeforeHours);
        Assert.False(result.CanApprove);
    }

    [Fact]
    public void AssessTransfer_BetweenDifferentAccounts_IsBlocked()
    {
        var balances = new List<VacationBalance>
        {
            TestData.Balance(1, HolidayTypes.Weeks1To5, new DateOnly(2025, 9, 1), new DateOnly(2026, 8, 31), 200m),
            TestData.Balance(2, HolidayTypes.Week6, new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), 0m)
        };

        var result = ApprovalAssessor.AssessTransfer(
            Transfer(37m), TestData.Today, balances, new List<PlannedVacationDay>(), TestData.FullTimeSchedules());

        Assert.True(result.Warnings.Any(w => w.Code == ApprovalIssueCodes.TransferTypeMismatch));
        Assert.False(result.CanApprove);
    }

    [Fact]
    public void AssessTransfer_ToAnEarlierPeriod_IsBlocked()
    {
        var result = ApprovalAssessor.AssessTransfer(
            Transfer(37m, from: 2, to: 1), TestData.Today, TransferBalances(), new List<PlannedVacationDay>(),
            TestData.FullTimeSchedules());

        Assert.True(result.Warnings.Any(w => w.Code == ApprovalIssueCodes.TransferNotForward));
        Assert.False(result.CanApprove);
    }

    [Fact]
    public void AssessTransfer_BalanceOfAnotherEmployee_IsBlocked()
    {
        var result = ApprovalAssessor.AssessTransfer(
            Transfer(37m, from: 1, to: 99), TestData.Today, TransferBalances(), new List<PlannedVacationDay>(),
            TestData.FullTimeSchedules());

        Assert.True(result.Warnings.Any(w => w.Code == ApprovalIssueCodes.BalanceNotFound));
        Assert.False(result.CanApprove);
    }
}