using Infra.Dtos;
using Microsoft.AspNetCore.Mvc;
using Service.VacationBalances;

namespace API.Controllers;

[ApiController]
[Route("api/vacation-balance")]
public class VacationBalanceController(VacationBalanceService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<VacationBalanceDto>> GetBalance([FromQuery] int employeeId)
    {
        var balance = await service.GetBalanceAsync(employeeId);
        return balance is null ? NotFound() : Ok(balance);
    }

    [HttpGet("projection")]
    public async Task<ActionResult<VacationProjectionDto>> GetProjection(
        [FromQuery] int employeeId,
        [FromQuery] DateOnly date)
    {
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
}
