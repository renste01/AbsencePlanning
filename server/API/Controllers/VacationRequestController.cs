using Infra.Dtos;
using Microsoft.AspNetCore.Mvc;
using Service.VacationRequests;

namespace API.Controllers;

[ApiController]
[Route("api/vacation-requests")]
public class VacationRequestController(VacationRequestService service) : ControllerBase
{
    [HttpPost("preview")]
    public async Task<ActionResult<VacationRequestPreviewDto>> Preview(
        [FromBody] CreateVacationRequestDto request)
    {
        var preview = await service.PreviewAsync(request);
        return preview is null ? NotFound() : Ok(preview);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateVacationRequestDto request)
    {
        var result = await service.CreateAsync(request);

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
}
