using Infra;
using Infra.Dtos;
using Infra.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

[ApiController]
[Route("api/calendar")]
[Authorize]
public class CalendarController(CalendarRepository repository) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<CalendarEventDto>>> GetEvents(
        [FromQuery] DateOnly fromDate,
        [FromQuery] DateOnly toDate)
    {
        return Ok(await repository.GetEventsAsync(fromDate, toDate));
    }
}
