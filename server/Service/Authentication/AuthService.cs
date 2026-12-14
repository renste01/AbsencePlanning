using Infra;
using Infra.Database;
using Infra.Entities;
using Infra.Repositories;
using LinqToDB;
using LinqToDB.Async;
using Service.Accrual;
using Service.WorkSchedules;

namespace Service.Authentication;

public class AuthService(
    DatabaseConnection db,
    UserAccountService userAccountService,
    WorkScheduleRepository workSchedules)
{
    private readonly DatabaseConnection _db = db;
    private readonly UserAccountService _userAccountService = userAccountService;
    private readonly WorkScheduleRepository _workSchedules = workSchedules;

    public async Task<UserAccount?> RegisterAsync(
        string firstName,
        string lastName,
        string email, 
        string password, 
        string userName,
        string roleName)
    {
        // Transaction to make sure everything gets saved or nothing gets saved in case of an error
        using var transaction = _db.BeginTransaction();

        var employee = new Employee
        {
            FirstName = firstName.Trim(),
            LastName = lastName.Trim(),
            EmployeeStartDate = DateOnly.FromDateTime(DateTime.Today)
        };
        employee.EmployeeId = await _db.InsertWithInt32IdentityAsync(employee);

        if (roleName == Roles.Employee)
        {
            var scheduleId = await GetDefaultFullTimeScheduleIdAsync();
            await _workSchedules.AssignAsync(
                employee.EmployeeId,
                scheduleId,
                employee.EmployeeStartDate);

            await CreateInitialVacationBalancesAsync(employee.EmployeeId, employee.EmployeeStartDate);
        }

        var user = await _userAccountService.CreateAsync(
            employee.EmployeeId,
            roleName,
            email,
            userName,
            password);

        if (user is null)
            return null;

        transaction.Commit();
        return user;
    }

    private async Task CreateInitialVacationBalancesAsync(int employeeId, DateOnly startDate)
    {
        foreach (var holidayType in new[] { HolidayTypes.Weeks1To5, HolidayTypes.Week6 })
        {
            var (periodStart, periodEnd) = AccrualCalculator.PeriodFor(
                holidayType, startDate.Year, startDate.Month);

            await _db.InsertAsync(new VacationBalance
            {
                EmployeeId = employeeId,
                HolidayType = holidayType,
                PeriodStartDate = periodStart,
                PeriodEndDate = periodEnd,
                EarnedHours = 0m,
                UsedHours = 0m,
                TransferredHours = 0m
            });
        }
    }

    public async Task AssignDefaultSchedulesToExistingEmployeesAsync()
    {
        using var transaction = _db.BeginTransaction();
        var employees = await _workSchedules.GetEmployeesWithoutScheduleAsync();

        if (employees.Count > 0)
        {
            var scheduleId = await GetDefaultFullTimeScheduleIdAsync();

            foreach (var employee in employees)
            {
                await _workSchedules.AssignAsync(
                    employee.EmployeeId,
                    scheduleId,
                    employee.EmployeeStartDate);
            }
        }

        transaction.Commit();
    }

    private async Task<int> GetDefaultFullTimeScheduleIdAsync()
    {
        var schedule = WorkScheduleDefaults.FullTime();
        var existing = await _workSchedules.FindAsync(schedule);
        if (existing is not null) return existing.WorkScheduleId;

        return await _workSchedules.InsertAsync(schedule);
    }

    public async Task<UserAccount?> LoginAsync(string userName, string password)
    {
        var normalizedUserName = userName.Trim().ToLowerInvariant();
        IQueryable<UserAccount> users = _db.UserAccounts;
        var user = await users.FirstOrDefaultAsync(
            u => u.UserName == normalizedUserName && !u.IsDeleted);
        var hasher = new PasswordHasher();
        
        
        if (user is null) 
            return null;

        return hasher.Verify(password, user.PasswordHash) ? user : null;
    }
}