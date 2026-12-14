namespace Infra.Dtos;

public class CreateVacationTransferDto
{
    public int FromVacationBalanceId { get; set; }
    public int ToVacationBalanceId { get; set; }
    public decimal Hours { get; set; }
}

public class VacationTransferRequestDto
{
    public int VacationTransferRequestId { get; set; }
    public string HolidayType { get; set; } = string.Empty;
    public int FromVacationBalanceId { get; set; }
    public DateOnly FromPeriodStart { get; set; }
    public int ToVacationBalanceId { get; set; }
    public DateOnly ToPeriodStart { get; set; }
    public decimal Hours { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime RequestedAt { get; set; }
    public string? RejectionReason { get; set; }
}

public class VacationTransferCreateResult
{
    public VacationTransferRequestDto? Request { get; set; }
    public List<ApprovalWarningDto> Issues { get; set; } = new();
    public bool EmployeeNotFound { get; set; }
}
