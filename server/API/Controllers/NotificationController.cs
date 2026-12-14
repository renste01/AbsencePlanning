using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Service.Notifications;

namespace API.Controllers;

[ApiController]
[Route("api/notifications")]
[Authorize]
public class NotificationController(NotificationService notificationService) : ControllerBase
{
    //gets the user id of the currently logged in user
    private int? GetUserId()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(value, out var id) ? id : null;
    }

    
    //Uses the userid to get the notifications for the currently logged in user
    [HttpGet]
    public async Task<ActionResult<List<NotificationDto>>> GetMine([FromQuery] bool onlyUnseen = false)
    {
        if (GetUserId() is not int userId) return Unauthorized();
        
        //waits for the deadline notification
        await notificationService.CreateDeadlineWarningIfDueAsync(userId);

        return Ok(await notificationService.GetForUserAsync(userId, onlyUnseen));
    }
    
    
    //gets the amount of unseen notifications
    [HttpGet("unseen-count")]
    public async Task<ActionResult<int>> GetUnseenCount()
    {
        if (GetUserId() is not int userId) return Unauthorized();

        return Ok(await notificationService.CountUnseenAsync(userId));
    }
    
    
    //marks notifications as seen
    [HttpPost("{id:int}/seen")]
    public async Task<IActionResult> MarkSeen(int id)
    {
        if (GetUserId() is not int userId) return Unauthorized();

        var found = await notificationService.MarkSeenAsync(userId, id);
        return found ? NoContent() : NotFound();
    }

    
    //marks all as seen
    [HttpPost("seen-all")]
    public async Task<IActionResult> MarkAllSeen()
    {
        if (GetUserId() is not int userId) return Unauthorized();

        await notificationService.MarkAllSeenAsync(userId);
        return NoContent();
    }
}