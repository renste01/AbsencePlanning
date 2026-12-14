using Infra;
using Infra.Database;
using Infra.Entities;
using LinqToDB;
using LinqToDB.Async;
using Npgsql;

namespace Service.Authentication;

public class UserAccountService(DatabaseConnection db)
{
    private readonly DatabaseConnection _db = db;

    public async Task<List<UserAccount>> GetAllAsync()
    {
        IQueryable<UserAccount> users = _db.UserAccounts.Where(u => !u.IsDeleted);
        return await users.ToListAsync();
    }

    public async Task<UserAccount?> GetByIdAsync(int id)
    {
        IQueryable<UserAccount> users = _db.UserAccounts.Where(u => !u.IsDeleted);
        return await users.FirstOrDefaultAsync(u => u.UserAccountId == id);
    }

    public async Task<UserAccount?> CreateAsync(
        int employeeId,
        string roleName,
        string email,
        string userName,
        string password)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        var normalizedUserName = userName.Trim().ToLowerInvariant();

        if (!IsValidRole(roleName))
            return null;

        IQueryable<UserAccount> users = _db.UserAccounts;

        if (await users.AnyAsync(u => u.Email == normalizedEmail))
            return null;

        if (await users.AnyAsync(u => u.UserName == normalizedUserName))
            return null;

        // Only one Accountant and one SystemOwner are allowed.
        if (IsSingletonRole(roleName) &&
            await users.AnyAsync(u => u.RoleName == roleName && !u.IsDeleted))
            return null;

        var hasher = new PasswordHasher();
        var user = new UserAccount
        {
            EmployeeId = employeeId,
            RoleName = roleName,
            Email = normalizedEmail,
            UserName = normalizedUserName,
            PasswordHash = hasher.Hash(password)
        };

        try
        {
            user.UserAccountId = await _db.InsertWithInt32IdentityAsync(user);
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            // THis protects against two registrations happening at the same time
            return null;
        }

        return user;
    }

    public async Task<UserAccount?> UpdateAsync(
        int id,
        int employeeId,
        string roleName,
        string email,
        string userName)
    {
        var user = await GetByIdAsync(id);
        if (user is null)
            return null;

        if (!IsValidRole(roleName))
            return null;

        var normalizedEmail = email.Trim().ToLowerInvariant();
        var normalizedUserName = userName.Trim().ToLowerInvariant();

        IQueryable<UserAccount> users = _db.UserAccounts;

        if (await users.AnyAsync(u =>
            u.UserAccountId != id &&
            u.Email == normalizedEmail))
            return null;

        if (await users.AnyAsync(u =>
            u.UserAccountId != id &&
            u.UserName == normalizedUserName))
            return null;

        if (IsSingletonRole(roleName) &&
            await users.AnyAsync(u =>
                u.UserAccountId != id &&
                u.RoleName == roleName &&
                !u.IsDeleted))
            return null;

        // Makes sure you can't delete last systemOwner account
        if (user.RoleName == Roles.SystemOwner &&
            roleName != Roles.SystemOwner &&
            !await users.AnyAsync(u =>
                u.UserAccountId != id &&
                u.RoleName == Roles.SystemOwner &&
                !u.IsDeleted))
            return null;

        user.EmployeeId = employeeId;
        user.RoleName = roleName;
        user.Email = normalizedEmail;
        user.UserName = normalizedUserName;

        try
        {
            await _db.UserAccounts
                .Where(u => u.UserAccountId == id)
                .UpdateAsync(u => new UserAccount
                {
                    EmployeeId = user.EmployeeId,
                    RoleName = user.RoleName,
                    Email = user.Email,
                    UserName = user.UserName
                });
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            return null;
        }

        return user;
    }

    public async Task<bool> ChangePasswordAsync(int id, string password)
    {
        var user = await GetByIdAsync(id);
        // Password changes is only for systemOwner
        if (user is null || !IsSingletonRole(user.RoleName))
            return false;

        user.PasswordHash = new PasswordHasher().Hash(password);
        await _db.UserAccounts
            .Where(u => u.UserAccountId == id)
            .UpdateAsync(u => new UserAccount
            {
                PasswordHash = user.PasswordHash
            });

        return true;
    }

    public async Task<bool> DeleteAsync(int id, int requestingUserAccountId)
    {
        var user = await GetByIdAsync(id);
        if (user is null)
            return false;

        if (user.UserAccountId == requestingUserAccountId)
            return false;

        // Keeps at least one SystemOwner account
        if (user.RoleName == Roles.SystemOwner &&
            !await _db.UserAccounts.AnyAsync(u =>
                u.UserAccountId != id &&
                u.RoleName == Roles.SystemOwner &&
                !u.IsDeleted))
            return false;

        var updatedRows = await _db.UserAccounts
            .Where(u => u.UserAccountId == id && !u.IsDeleted)
            .Set(u => u.IsDeleted, true)
            .UpdateAsync();

        return updatedRows > 0;
    }

    private static bool IsValidRole(string roleName)
    {
        return roleName is Roles.Employee or Roles.Accountant or Roles.SystemOwner;
    }

    private static bool IsSingletonRole(string roleName)
    {
        return roleName is Roles.Accountant or Roles.SystemOwner;
    }
}
