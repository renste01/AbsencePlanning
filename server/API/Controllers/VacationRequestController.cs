using Infra.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Service.VacationRequests;

namespace API.Controllers;

[ApiController]
[Route("api/vacation-requests")]
[Authorize]
public class VacationRequestController(VacationRequestService service) : ControllerBase
{
    [HttpGet("mine")]
    public async Task<ActionResult<List<EmployeeVacationRequestDto>>> GetMine()
    {
        if (User.GetEmployeeId() is not int employeeId) return Unauthorized();

        return Ok(await service.GetMineAsync(employeeId));
    }

    [HttpPost("preview")]
    public async Task<ActionResult<VacationRequestPreviewDto>> Preview(
        [FromBody] CreateVacationRequestDto request)
    {
        if (User.GetEmployeeId() is not int employeeId) return Unauthorized();

        var preview = await service.PreviewAsync(employeeId, request);
        return preview is null ? NotFound() : Ok(preview);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateVacationRequestDto request)
    {
        if (User.GetEmployeeId() is not int employeeId) return Unauthorized();

        var result = await service.CreateAsync(employeeId, request);

        if (result is null) return NotFound();

        if (!result.Succeeded || result.Created is null)
        {
            var errors = result.Preview.Issues
                .GroupBy(i => i.Field)
                .ToDictionary(g => g.Key, g => g.Select(i => i.Message).ToArray());

            var problem = new ValidationProblemDetails(errors)
            {
                Status = StatusCodes.Status400BadRequest
            };
            problem.Extensions["codes"] = result.Preview.Issues.Select(i => i.Code).ToArray();

            return BadRequest(problem);
        }

        return Created($"/api/vacation-requests/{result.Created.VacationRequestId}", result.Created);
    }

    [HttpPost("{id:int}/cancellation")]
    public async Task<IActionResult> RequestCancellation([FromRoute] int id)
    {
        if (User.GetEmployeeId() is not int employeeId) return Unauthorized();

        var status = await service.RequestCancellationAsync(employeeId, id);
        return status switch
        {
            VacationCancellationStatus.Requested => NoContent(),
            VacationCancellationStatus.NotFound => NotFound(),
            _ => Conflict()
        };
    }
}
