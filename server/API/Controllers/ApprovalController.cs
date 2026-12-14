using Infra.Dtos;
using Infra.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Service.Approvals;

namespace API.Controllers;

[ApiController]
[Route("api/approvals")]
[Authorize(Roles = Roles.Accountant)]
public class ApprovalController(ApprovalService service) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetItems(
        [FromQuery] string? view,
        [FromQuery] string? kind)
    {
        if (User.GetUserAccountId() is not int accountantUserAccountId) return Unauthorized();

        var chosenView = string.IsNullOrEmpty(view) ? ApprovalViews.Pending : view;
        var errors = new Dictionary<string, string[]>();

        if (chosenView != ApprovalViews.Pending && chosenView != ApprovalViews.Processed)
            errors["view"] = ["The view must be 'pending' or 'processed'."];

        if (!string.IsNullOrEmpty(kind) && !ApprovalKinds.IsValid(kind))
            errors["kind"] = ["The kind must be 'vacation', 'cancellation' or 'transfer'."];

        if (errors.Count > 0) return Invalid(errors);

        var result = await service.GetItemsAsync(accountantUserAccountId, chosenView, kind);

        if (result.Status == ApprovalStatus.Forbidden)
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: result.Message);

        return Ok(result.Value);
    }

    [HttpPost("{kind}/{id:int}/approve")]
    public async Task<IActionResult> Approve(
        [FromRoute] string kind,
        [FromRoute] int id)
    {
        if (!ApprovalKinds.IsValid(kind)) return NotFound();
        if (User.GetUserAccountId() is not int accountantUserAccountId) return Unauthorized();

        var result = await service.ApproveAsync(accountantUserAccountId, kind, id);
        return Map(result);
    }

    [HttpPost("{kind}/{id:int}/reject")]
    public async Task<IActionResult> Reject(
        [FromRoute] string kind,
        [FromRoute] int id,
        [FromBody] RejectApprovalDto body)
    {
        if (!ApprovalKinds.IsValid(kind)) return NotFound();
        if (User.GetUserAccountId() is not int accountantUserAccountId) return Unauthorized();

        var result = await service.RejectAsync(accountantUserAccountId, kind, id, body.Reason);
        return Map(result);
    }

    private IActionResult Map(ApprovalResult<ApprovalResultDto> result)
    {
        switch (result.Status)
        {
            case ApprovalStatus.Ok:
                return Ok(result.Value);
            case ApprovalStatus.NotFound:
                return NotFound();
            case ApprovalStatus.Forbidden:
                return Problem(statusCode: StatusCodes.Status403Forbidden, title: result.Message);
            case ApprovalStatus.Conflict:
                return Problem(statusCode: StatusCodes.Status409Conflict, title: result.Message);
            default:
                var errors = result.Issues
                    .GroupBy(i => i.Code)
                    .ToDictionary(g => g.Key, g => g.Select(i => i.Message).ToArray());

                return Invalid(errors);
        }
    }

    private IActionResult Invalid(Dictionary<string, string[]> errors)
    {
        return BadRequest(new ValidationProblemDetails(errors)
        {
            Status = StatusCodes.Status400BadRequest
        });
    }
}
