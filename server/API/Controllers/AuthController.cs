using System.ComponentModel.DataAnnotations;
using Infra.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Service;

namespace API.Controllers;

[ApiController]
[Route("api/auth")]

//authenticates log ins and registers of users. May need changes.
public class AuthController : ControllerBase
{
    private readonly Authservice _authservice;
    private readonly JwtTokenService _jwttokenservice;

    public AuthController(
        Authservice authservice,
        JwtTokenService jwttokenservice)
    {
        _authservice = authservice;
        _jwttokenservice = jwttokenservice;
    }

    public record RegisterRequest(
        [Required, MinLength(1)] string FirstName,
        [Required, MinLength(1)] string LastName,
        [Required, EmailAddress] string Email,
        [Required, MinLength(8)] string Password,
        [Required, MinLength(1)] string UserName,
        [Required, RegularExpression("^(Employee|Accountant|SystemOwner)$")] string RoleName);

    public record LoginRequest(
        [Required] string UserName,
        [Required] string Password);

    public record AuthResponse(
        int Id,
        int EmployeeId,
        string Email,
        string UserName,
        string RoleName,
        string Token);

    public record RegisteredUserResponse(
        int UserAccountId,
        int EmployeeId,
        string RoleName,
        string Email,
        string UserName);

    [Authorize(Roles = Roles.SystemOwner)]
    [HttpPost("register")]
    public async Task<ActionResult<RegisteredUserResponse>> Register(RegisterRequest request)
    {
        var user = await _authservice.RegisterAsync(
            request.FirstName,
            request.LastName,
            request.Email,
            request.Password,
            request.UserName,
            request.RoleName);

        if (user is null)
            return Conflict("Email, username or role is already in use.");

        return Created($"/api/users/{user.UserAccountId}", new RegisteredUserResponse(
            user.UserAccountId,
            user.EmployeeId,
            user.RoleName,
            user.Email,
            user.UserName));
    }

    [HttpPost("login")]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest request)
    {
        var user = await _authservice.LoginAsync(
            request.UserName,
            request.Password);
        
        if (user is null)
            return Unauthorized("Invalid username or password.");

        var token = _jwttokenservice.CreateToken(user);
        
        return Ok(new AuthResponse(
            user.UserAccountId,
            user.EmployeeId,
            user.Email,
            user.UserName,
            user.RoleName,
            token));
    }
}