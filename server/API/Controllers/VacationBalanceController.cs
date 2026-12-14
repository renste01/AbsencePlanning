using Infra.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Service.VacationBalances;

namespace API.Controllers;

[ApiController]
[Route("api/vacation-balance")]
[Authorize]
public class VacationBalanceController(VacationBalanceService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<VacationBalanceDto>> GetBalance()
    {
        if (User.GetEmployeeId() is not int employeeId) return Unauthorized();

        var balance = await service.GetBalanceAsync(employeeId);
        return balance is null ? NotFound() : Ok(balance);
    }

    [HttpGet("projection")]
    public async Task<ActionResult<VacationProjectionDto>> GetProjection(
        [FromQuery] DateOnly date)
    {
        if (User.GetEmployeeId() is not int employeeId) return Unauthorized();

        if (date < service.Today())
        {
            return BadRequest(new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                ["date"] = ["The date must be today or later."]
            })
            {
                Status = StatusCodes.Status400BadRequest
            });
        }

        var projection = await service.GetProjectionAsync(employeeId, date);
        return projection is null ? NotFound() : Ok(projection);
    }

    [HttpGet("transfers")]
    public async Task<ActionResult<List<VacationTransferRequestDto>>> GetMyTransfers()
    {
        if (User.GetEmployeeId() is not int employeeId) return Unauthorized();

        return Ok(await service.GetMyTransfersAsync(employeeId));
    }

    [HttpPost("transfers")]
    public async Task<IActionResult> RequestTransfer([FromBody] CreateVacationTransferDto request)
    {
        if (User.GetEmployeeId() is not int employeeId) return Unauthorized();

        var result = await service.RequestTransferAsync(employeeId, request);
        if (result.EmployeeNotFound) return NotFound();

        if (result.Request is null)
        {
            var errors = result.Issues
                .GroupBy(issue => issue.Code)
                .ToDictionary(group => group.Key, group => group.Select(issue => issue.Message).ToArray());
            return BadRequest(new ValidationProblemDetails(errors)
            {
                Status = StatusCodes.Status400BadRequest
            });
        }

        return Created("/api/vacation-balance/transfers", result.Request);
    }
}
