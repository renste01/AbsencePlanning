using Infra.Database;
using Infra.Entities;
using LinqToDB;
using LinqToDB.Async;

namespace Infra.Repositories;

public class WorkScheduleRepository(DatabaseConnection db)
{
    public async Task<WorkSchedule?> FindAsync(WorkSchedule schedule)
    {
        return await db.WorkSchedules.FirstOrDefaultAsync(s =>
            s.MondayFrom == schedule.MondayFrom
            && s.MondayTo == schedule.MondayTo
            && s.TuesdayFrom == schedule.TuesdayFrom
            && s.TuesdayTo == schedule.TuesdayTo
            && s.WednesdayFrom == schedule.WednesdayFrom
            && s.WednesdayTo == schedule.WednesdayTo
            && s.ThursdayFrom == schedule.ThursdayFrom
            && s.ThursdayTo == schedule.ThursdayTo
            && s.FridayFrom == schedule.FridayFrom
            && s.FridayTo == schedule.FridayTo);
    }

    public async Task<int> InsertAsync(WorkSchedule schedule)
    {
        return await db.InsertWithInt32IdentityAsync(schedule);
    }

    public async Task<List<Employee>> GetEmployeesWithoutScheduleAsync()
    {
        return await db.Employees
            .Where(employee =>
                db.UserAccounts.Any(account =>
                    account.EmployeeId == employee.EmployeeId
                    && account.RoleName == Roles.Employee
                    && !account.IsDeleted)
                && !db.WorkSchedulePeriods.Any(period =>
                    period.EmployeeId == employee.EmployeeId))
            .ToListAsync();
    }

    public async Task AssignAsync(int employeeId, int workScheduleId, DateOnly startDate)
    {
        await db.InsertAsync(new WorkSchedulePeriod
        {
            EmployeeId = employeeId,
            WorkScheduleId = workScheduleId,
            StartDate = startDate
        });
    }
}
