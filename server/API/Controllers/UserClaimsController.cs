using System.Security.Claims;

namespace API.Controllers;

internal static class UserClaimsController
{
    public static int? GetUserAccountId(this ClaimsPrincipal user)
    {
        return int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : null;
    }

    public static int? GetEmployeeId(this ClaimsPrincipal user)
    {
        return int.TryParse(user.FindFirstValue("employeeId"), out var id)
            ? id
            : null;
    }
}
