using System.Security.Claims;
using Infra.Dtos;
using Infra.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Service;

namespace API.Controllers;

[ApiController]
[Route("api/accrual")]
public class AccrualController(AccrualService service) : ControllerBase
{
    private int? GetUserId()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(value, out var id) ? id : null;
    }

    [HttpGet("mine")]
    [Authorize]
    [ProducesResponseType(typeof(List<AccrualHistoryItemDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<List<AccrualHistoryItemDto>>> GetMine()
    {
        if (GetUserId() is not int userId) return Unauthorized();

        var history = await service.GetHistoryForUserAsync(userId);

        if (history is null) return NotFound();

        return Ok(history);
    }

    [HttpPost("preview")]
    [Authorize(Roles = Roles.SystemOwner)]
    [ProducesResponseType(typeof(AccrualRunResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AccrualRunResultDto>> Preview(AccrualMonthDto request)
    {
        if (!IsValidMonth(request)) return ValidationProblem(ModelState);

        return Ok(await service.PreviewAsync(request.Year, request.Month));
    }

    [HttpPost("run")]
    [Authorize(Roles = Roles.SystemOwner)]
    [ProducesResponseType(typeof(AccrualRunResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AccrualRunResultDto>> Run(AccrualMonthDto request)
    {
        if (!IsValidMonth(request)) return ValidationProblem(ModelState);

        return Ok(await service.RunAsync(request.Year, request.Month));
    }

    private bool IsValidMonth(AccrualMonthDto request)
    {
        var error = AccrualCalculator.ValidateMonth(request.Year, request.Month, service.Today());

        if (error is not null) ModelState.AddModelError("month", error);

        return ModelState.IsValid;
    }
}