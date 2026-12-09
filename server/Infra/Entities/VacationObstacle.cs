using LinqToDB.Mapping;

namespace Infra.Entities;

[Table("VacationObstacle")]
public class VacationObstacle
{
    [PrimaryKey, Identity] public int VacationObstacleId { get; set; }

    [Column, NotNull] public int VacationRequestId { get; set; }

    [Column, NotNull] public DateOnly Date { get; set; }

    [Column, NotNull] public bool IsIllness { get; set; }

    [Column, NotNull] public bool IsParentalLeave { get; set; }

    [Column, NotNull] public bool IsStrike { get; set; }

    [Column, NotNull] public bool IsOther { get; set; }

    [Column] public string? OtherReason { get; set; }

    [Column, NotNull] public bool DocumentationShown { get; set; }

    [Column, NotNull] public bool WeekSixSpecialCase { get; set; }

    [Column, NotNull] public bool DoctorNoteRequested { get; set; }

    [Column(Precision = 8, Scale = 2), NotNull]
    public decimal HoursReturned { get; set; }

    [Column, NotNull] public DateTime RegisteredAt { get; set; }

    [Association(ThisKey = nameof(VacationRequestId), OtherKey = nameof(VacationRequest.VacationRequestId))]
    public VacationRequest? VacationRequest { get; set; }
}
