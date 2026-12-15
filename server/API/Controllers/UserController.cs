using System.ComponentModel.DataAnnotations;
using Infra.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Service.Authentication;

namespace API.Controllers;

[ApiController]
[Authorize(Roles = Roles.SystemOwner)]
[Route("api/users")]
public class UserController(UserAccountService userAccountService) : ControllerBase
{
    public record UserResponse(
        int UserAccountId,
        int EmployeeId,
        string RoleName,
        string Email,
        string UserName);

    public record CreateUserRequest(
        [Required] int EmployeeId,
        [Required, RegularExpression("^(Employee|Accountant|SystemOwner)$")] string RoleName,
        [Required, EmailAddress] string Email,
        [Required, MinLength(1)] string UserName,
        [Required, MinLength(8)] string Password);

    public record UpdateUserRequest(
        [Required] int EmployeeId,
        [Required, RegularExpression("^(Employee|Accountant|SystemOwner)$")] string RoleName,
        [Required, EmailAddress] string Email,
        [Required, MinLength(1)] string UserName);

    public record ChangePasswordRequest(
        [Required, MinLength(8)] string Password);

    [HttpGet]
    public async Task<ActionResult<List<UserResponse>>> GetAll()
    {
        var users = await userAccountService.GetAllAsync();
        return Ok(users.Select(ToResponse).ToList());
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<UserResponse>> GetById(int id)
    {
        var user = await userAccountService.GetByIdAsync(id);

        if (user is null)
            return NotFound();

        return Ok(ToResponse(user));
    }

    [HttpPost]
    public async Task<ActionResult<UserResponse>> Create(CreateUserRequest request)
    {
        var user = await userAccountService.CreateAsync(
            request.EmployeeId,
            request.RoleName,
            request.Email,
            request.UserName,
            request.Password);

        if (user is null)
            return Conflict("Email, username or role is already in use.");

        return CreatedAtAction(
            nameof(GetById),
            new { id = user.UserAccountId },
            ToResponse(user));
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<UserResponse>> Update(
        int id,
        UpdateUserRequest request)
    {
        var user = await userAccountService.UpdateAsync(
            id,
            request.EmployeeId,
            request.RoleName,
            request.Email,
            request.UserName);

        if (user is null)
        {
            var existingUser = await userAccountService.GetByIdAsync(id);
            if (existingUser is null)
                return NotFound();

            return Conflict("Email, username or role is already in use.");
        }

        return Ok(ToResponse(user));
    }

    [HttpPut("{id:int}/password")]
    public async Task<IActionResult> ChangePassword(
        int id,
        ChangePasswordRequest request)
    {
        var changed = await userAccountService.ChangePasswordAsync(id, request.Password);
        if (changed)
            return NoContent();

        var user = await userAccountService.GetByIdAsync(id);
        if (user is null)
            return NotFound();

        return BadRequest("Only the Accountant and SystemOwner passwords can be changed here.");
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var requestingUserAccountId = User.GetUserAccountId();
        if (requestingUserAccountId is null)
            return Unauthorized();

        var deleted = await userAccountService.DeleteAsync(id, requestingUserAccountId.Value);
        if (deleted)
            return NoContent();

        var user = await userAccountService.GetByIdAsync(id);
        if (user is null)
            return NotFound();

        return Conflict("You cannot delete your own account or the only active SystemOwner account.");
    }

    private static UserResponse ToResponse(UserAccount user)
    {
        return new UserResponse(
            user.UserAccountId,
            user.EmployeeId,
            user.RoleName,
            user.Email,
            user.UserName);
    }
}
