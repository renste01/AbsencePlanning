namespace Infra.Dtos;

public class RegisterVacationObstacleDto
{
    public int VacationRequestId { get; set; }
    public List<DateOnly>? Dates { get; set; } = new();
    public bool Illness { get; set; }
    public bool ParentalLeave { get; set; }
    public bool Strike { get; set; }
    public bool Other { get; set; }
    public string? OtherReason { get; set; }
    public bool DocumentationShown { get; set; }
    public bool WeekSixSpecialCase { get; set; }
    public bool DoctorNoteRequested { get; set; }
}

public class VacationObstacleDayDto
{
    public int VacationObstacleId { get; set; }
    public int VacationRequestId { get; set; }
    public int EmployeeId { get; set; }
    public DateOnly Date { get; set; }
    public bool Illness { get; set; }
    public bool ParentalLeave { get; set; }
    public bool Strike { get; set; }
    public bool Other { get; set; }
    public string? OtherReason { get; set; }
    public bool DocumentationShown { get; set; }
    public bool WeekSixSpecialCase { get; set; }
    public bool DoctorNoteRequested { get; set; }
    public decimal HoursReturned { get; set; }
    public DateTime RegisteredAt { get; set; }
}
