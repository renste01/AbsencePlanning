using Infra.Entities;

namespace Service.WorkSchedules;

public static class WorkScheduleDefaults
{
    public static WorkSchedule FullTime() => new()
    {
        MondayFrom = new TimeOnly(8, 0),
        MondayTo = new TimeOnly(15, 30),
        TuesdayFrom = new TimeOnly(8, 0),
        TuesdayTo = new TimeOnly(15, 30),
        WednesdayFrom = new TimeOnly(8, 0),
        WednesdayTo = new TimeOnly(15, 30),
        ThursdayFrom = new TimeOnly(8, 0),
        ThursdayTo = new TimeOnly(15, 30),
        FridayFrom = new TimeOnly(8, 0),
        FridayTo = new TimeOnly(15, 0)
    };
}
