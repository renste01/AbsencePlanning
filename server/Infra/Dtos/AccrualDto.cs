using System.ComponentModel.DataAnnotations;

namespace Infra.Dtos;

public class AccrualMonthDto
{
    [Range(2000, 2100)]
    public int Year { get; set; }

    [Range(1, 12)]
    public int Month { get; set; }
}

public class AccrualLineDto
{
    public int EmployeeId { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public string HolidayType { get; set; } = string.Empty;
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
    public decimal Hours { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? Message { get; set; }
}

public class AccrualRunResultDto
{
    public int Year { get; set; }
    public int Month { get; set; }
    public bool DryRun { get; set; }
    public int Credited { get; set; }
    public int WouldCredit { get; set; }
    public int AlreadyCredited { get; set; }
    public int Skipped { get; set; }
    public int Failed { get; set; }
    public decimal TotalHours { get; set; }
    public List<AccrualLineDto> Lines { get; set; } = new();
}

public class AccrualHistoryItemDto
{
    public DateOnly Month { get; set; }
    public string HolidayType { get; set; } = string.Empty;
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
    public decimal Hours { get; set; }
    public decimal RunningTotalHours { get; set; }
}