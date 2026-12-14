using Infra;
using Infra.Dtos;
using Infra.Entities;
using Infra.Repositories;

namespace Service.VacationObstacles;

public enum VacationObstacleStatus
{
    Registered,
    VacationRequestNotFound,
    VacationNotApproved,
    InvalidRequest,
    Conflict
}

public class VacationObstacleResult
{
    public VacationObstacleStatus Status { get; init; }
    public List<VacationObstacleDayDto> Days { get; init; } = new();
}

public class VacationObstacleService(
    VacationObstacleRepository repository,
    TimeProvider timeProvider)
{
    public async Task<VacationObstacleResult> RegisterAsync(RegisterVacationObstacleDto request)
    {
        var dates = request.Dates ?? new List<DateOnly>();
        var hasAnyObstacle = request.Illness || request.ParentalLeave || request.Strike || request.Other;
        var otherReason = string.IsNullOrWhiteSpace(request.OtherReason)
            ? null
            : request.OtherReason.Trim();

        if (dates.Count == 0
            || dates.Distinct().Count() != dates.Count
            || !hasAnyObstacle
            || (request.Other && string.IsNullOrWhiteSpace(otherReason))
            || (!request.Other && otherReason is not null)
            || (otherReason?.Length > 500)
            || (request.DocumentationShown && !request.Illness)
            || (request.DoctorNoteRequested && !request.Illness))
            return Result(VacationObstacleStatus.InvalidRequest);

        var vacation = await repository.GetVacationRequestAsync(request.VacationRequestId);
        if (vacation is null)
            return Result(VacationObstacleStatus.VacationRequestNotFound);

        if (vacation.RequestStatus != RequestStatuses.Approved)
            return Result(VacationObstacleStatus.VacationNotApproved);

        if ((request.WeekSixSpecialCase || request.DoctorNoteRequested)
            && (vacation.HolidayType != HolidayTypes.Week6 || !request.Illness))
            return Result(VacationObstacleStatus.InvalidRequest);

        if (dates.Any(date => date > vacation.EndDate))
            return Result(VacationObstacleStatus.InvalidRequest);

        var vacationDays = await repository.GetVacationDaysAsync(vacation.VacationRequestId);
        var vacationDaysByDate = vacationDays.ToDictionary(day => day.Date);
        var obstacles = await repository.GetObstaclesAsync(vacation.VacationRequestId);
        var obstaclesByDate = obstacles.ToDictionary(obstacle => obstacle.Date);
        var registeredAt = timeProvider.GetUtcNow().UtcDateTime;

        foreach (var date in dates)
        {
            if (!obstaclesByDate.TryGetValue(date, out var obstacle))
            {
                obstacle = new VacationObstacle
                {
                    VacationRequestId = vacation.VacationRequestId,
                    Date = date
                };
                obstaclesByDate.Add(date, obstacle);
            }

            obstacle.IsIllness |= request.Illness;
            obstacle.IsParentalLeave |= request.ParentalLeave;
            obstacle.IsStrike |= request.Strike;
            obstacle.IsOther |= request.Other;
            obstacle.OtherReason = otherReason ?? obstacle.OtherReason;
            obstacle.DocumentationShown |= request.DocumentationShown;
            obstacle.WeekSixSpecialCase |= request.WeekSixSpecialCase;
            obstacle.DoctorNoteRequested |= request.DoctorNoteRequested;
            obstacle.RegisteredAt = registeredAt;
        }

        var illnessDayNumbers = obstaclesByDate.Values
            .Where(obstacle => obstacle.IsIllness && vacationDaysByDate.ContainsKey(obstacle.Date))
            .OrderBy(obstacle => obstacle.Date)
            .Select((obstacle, index) => new { obstacle.Date, DayNumber = index + 1 })
            .ToDictionary(item => item.Date, item => item.DayNumber);

        foreach (var obstacle in obstaclesByDate.Values)
        {
            obstacle.HoursReturned = 0;

            if (!vacationDaysByDate.TryGetValue(obstacle.Date, out var vacationDay))
                continue;

            obstacle.HoursReturned = CalculateHoursReturned(
                vacation.HolidayType,
                vacationDay.Hours,
                obstacle.IsIllness,
                illnessDayNumbers.GetValueOrDefault(obstacle.Date),
                obstacle.DocumentationShown,
                obstacle.WeekSixSpecialCase,
                obstacle.IsParentalLeave || obstacle.IsStrike || obstacle.IsOther);
        }

        var allObstacles = obstaclesByDate.Values.ToList();
        if (!await repository.SaveAsync(allObstacles))
            return Result(VacationObstacleStatus.Conflict);

        return new VacationObstacleResult
        {
            Status = VacationObstacleStatus.Registered,
            Days = allObstacles
                .OrderBy(obstacle => obstacle.Date)
                .Select(obstacle => ToDto(obstacle, vacation))
                .ToList()
        };
    }

    public async Task<List<VacationObstacleDayDto>?> GetDaysAsync(int vacationRequestId)
    {
        var vacation = await repository.GetVacationRequestAsync(vacationRequestId);
        if (vacation is null || vacation.RequestStatus != RequestStatuses.Approved)
            return null;

        var obstacles = await repository.GetObstaclesAsync(vacationRequestId);
        return obstacles
            .OrderBy(obstacle => obstacle.Date)
            .Select(obstacle => ToDto(obstacle, vacation))
            .ToList();
    }

    public static decimal CalculateHoursReturned(
        string holidayType,
        decimal vacationHours,
        bool illness,
        int sickDayNumber,
        bool documentationShown,
        bool weekSixSpecialCase,
        bool otherObstacle)
    {
        if (otherObstacle)
            return vacationHours;

        if (!illness)
            return 0m;

        if (holidayType == HolidayTypes.Weeks1To5)
            return sickDayNumber > 5 && documentationShown ? vacationHours : 0m;

        if (holidayType == HolidayTypes.Week6)
            return weekSixSpecialCase ? vacationHours : 0m;

        return 0m;
    }

    private static VacationObstacleResult Result(VacationObstacleStatus status)
    {
        return new VacationObstacleResult { Status = status };
    }

    private static VacationObstacleDayDto ToDto(VacationObstacle obstacle, VacationRequest vacation)
    {
        return new VacationObstacleDayDto
        {
            VacationObstacleId = obstacle.VacationObstacleId,
            VacationRequestId = vacation.VacationRequestId,
            EmployeeId = vacation.EmployeeId,
            Date = obstacle.Date,
            Illness = obstacle.IsIllness,
            ParentalLeave = obstacle.IsParentalLeave,
            Strike = obstacle.IsStrike,
            Other = obstacle.IsOther,
            OtherReason = obstacle.OtherReason,
            DocumentationShown = obstacle.DocumentationShown,
            WeekSixSpecialCase = obstacle.WeekSixSpecialCase,
            DoctorNoteRequested = obstacle.DoctorNoteRequested,
            HoursReturned = obstacle.HoursReturned,
            RegisteredAt = obstacle.RegisteredAt
        };
    }
}
