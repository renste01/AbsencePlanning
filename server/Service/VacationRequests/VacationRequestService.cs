using Infra;
using Infra.Dtos;
using Infra.Entities;
using Infra.Repositories;

namespace Service.VacationRequests;

public class VacationRequestCreateResult
{
    public bool Succeeded { get; set; }
    public VacationRequestCreatedDto? Created { get; set; }
    public VacationRequestPreviewDto Preview { get; set; } = new();
}

public class VacationRequestService(
    VacationRequestRepository requestRepository,
    VacationBalanceRepository balanceRepository,
    TimeProvider timeProvider)
{
    public DateOnly Today()
    {
        return DateOnly.FromDateTime(timeProvider.GetLocalNow().DateTime);
    }

    public Task<List<EmployeeVacationRequestDto>> GetMineAsync(int employeeId)
    {
        return requestRepository.GetEmployeeRequestsAsync(employeeId);
    }

    public async Task<VacationCancellationStatus> RequestCancellationAsync(int employeeId, int vacationRequestId)
    {
        var request = await requestRepository.GetEmployeeRequestAsync(employeeId, vacationRequestId);
        if (request is null) return VacationCancellationStatus.NotFound;
        if (request.RequestStatus != RequestStatuses.Approved) return VacationCancellationStatus.Conflict;

        var created = await requestRepository.CreateCancellationRequestAsync(
            employeeId, vacationRequestId, timeProvider.GetUtcNow().UtcDateTime);

        return created ? VacationCancellationStatus.Requested : VacationCancellationStatus.Conflict;
    }

    public async Task<VacationRequestPreviewDto?> PreviewAsync(
        int employeeId, CreateVacationRequestDto request)
    {
        var employee = await requestRepository.GetEmployeeAsync(employeeId);
        if (employee is null) return null;

        return await EvaluateAsync(employeeId, request, employee);
    }

    public async Task<VacationRequestCreateResult?> CreateAsync(
        int employeeId, CreateVacationRequestDto request)
    {
        var employee = await requestRepository.GetEmployeeAsync(employeeId);
        if (employee is null) return null;

        var preview = await EvaluateAsync(employeeId, request, employee);
        if (!preview.IsValid) return new VacationRequestCreateResult { Succeeded = false, Preview = preview };

        var requestedAt = timeProvider.GetUtcNow().UtcDateTime;

        var entity = new VacationRequest
        {
            EmployeeId = employeeId,
            StartDate = request.StartDate,
            EndDate = request.EndDate,
            HolidayType = request.HolidayType,
            RequestedHours = preview.TotalHours,
            RequestStatus = RequestStatuses.Pending,
            RequestedAt = requestedAt
        };

        var days = preview.Days
            .Where(d => d.SkipReason == null)
            .Select(d => new VacationRequestDay { Date = d.Date, Hours = d.Hours })
            .ToList();

        var requestId = await requestRepository.InsertRequestAsync(entity, days);

        return new VacationRequestCreateResult
        {
            Succeeded = true,
            Preview = preview,
            Created = new VacationRequestCreatedDto
            {
                VacationRequestId = requestId,
                EmployeeId = employeeId,
                HolidayType = request.HolidayType,
                StartDate = request.StartDate,
                EndDate = request.EndDate,
                TotalDays = preview.TotalDays,
                RequestedHours = preview.TotalHours,
                RequestStatus = entity.RequestStatus,
                RequestedAt = requestedAt
            }
        };
    }

    private async Task<VacationRequestPreviewDto> EvaluateAsync(
        int employeeId, CreateVacationRequestDto request, Employee employee)
    {
        var today = Today();

        var rangeIsUsable = request.EndDate >= request.StartDate
                            && request.EndDate.DayNumber - request.StartDate.DayNumber + 1
                            <= VacationRequestEvaluator.MaxRangeDays;

        var holidays = rangeIsUsable
            ? await requestRepository.GetPublicHolidaysAsync(request.StartDate, request.EndDate)
            : new List<PublicHoliday>();

        var schedules = await balanceRepository.GetSchedulesAsync(employeeId);
        var balances = await balanceRepository.GetBalancesAsync(employeeId);
        var reserved = await requestRepository.GetReservedDaysAsync(employeeId, today);
        var rules = await balanceRepository.GetHolidayRulesAsync();

        return VacationRequestEvaluator.Evaluate(request, today, employee, schedules, holidays, balances, reserved, rules);
    }

}

public enum VacationCancellationStatus
{
    Requested,
    NotFound,
    Conflict
}