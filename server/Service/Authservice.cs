using Infra;
using Infra.Entities;
using LinqToDB;
using LinqToDB.Async;

namespace Service;

public class Authservice(DatabaseConnection db, UserAccountService userAccountService)
{
    private readonly DatabaseConnection _db = db;
    private readonly UserAccountService _userAccountService = userAccountService;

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


    public async Task<UserAccount?> LoginAsync(string userName, string password)
    {
        var normalizedUserName = userName.Trim().ToLowerInvariant();
        IQueryable<UserAccount> users = _db.UserAccounts;
        var user = await users.FirstOrDefaultAsync(u => u.UserName == normalizedUserName);
        var hasher = new PasswordHasher();
        
        
        if (user is null) 
            return null;

        return hasher.Verify(password, user.PasswordHash) ? user : null;
    }
}