using Infra.Dtos;
using Infra.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Service.VacationObstacles;

namespace API.Controllers;

[ApiController]
[Route("api/vacation-obstacles")]
[Authorize(Roles = Roles.Accountant)]
public class VacationObstacleController(VacationObstacleService service) : ControllerBase
{
    [HttpGet("{vacationRequestId:int}")]
    public async Task<ActionResult<List<VacationObstacleDayDto>>> GetDays(
        [FromRoute] int vacationRequestId)
    {
        var days = await service.GetDaysAsync(vacationRequestId);
        return days is null ? NotFound() : Ok(days);
    }

    [HttpPost]
    public async Task<IActionResult> Register([FromBody] RegisterVacationObstacleDto request)
    {
        var result = await service.RegisterAsync(request);
        return result.Status switch
        {
            VacationObstacleStatus.Registered => Ok(result.Days),
            VacationObstacleStatus.VacationRequestNotFound => NotFound(),
            VacationObstacleStatus.VacationNotApproved =>
                Problem(
                    statusCode: StatusCodes.Status409Conflict,
                    title: "Holiday obstacles can only be registered for approved vacation."),
            VacationObstacleStatus.Conflict =>
                Problem(
                    statusCode: StatusCodes.Status409Conflict,
                    title: "One or more dates were registered at the same time. Try again."),
            _ => BadRequest(new ValidationProblemDetails(new Dictionary<string, string[]>
                {
                    ["request"] = ["Check the selected dates and obstacle options. 'Other' requires a reason."]
                })
                {
                    Status = StatusCodes.Status400BadRequest
                })
        };
    }
}
