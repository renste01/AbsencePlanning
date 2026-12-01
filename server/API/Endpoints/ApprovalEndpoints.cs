using Infra.Dtos;
using Microsoft.AspNetCore.Http.HttpResults;
using Service;

namespace API.Endpoints;

public static class ApprovalEndpoints
{
    public static void MapApprovalEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/approvals").WithTags("Approvals");

        group.MapGet("/", async Task<Results<Ok<List<ApprovalItemDto>>, ValidationProblem, ProblemHttpResult>> (
            int accountantUserAccountId,
            string? view,
            string? kind,
            ApprovalService service) =>
        {
            var chosenView = string.IsNullOrEmpty(view) ? ApprovalViews.Pending : view;
            var errors = new Dictionary<string, string[]>();

            if (chosenView != ApprovalViews.Pending && chosenView != ApprovalViews.Processed)
                errors["view"] = ["The view must be 'pending' or 'processed'."];

            if (!string.IsNullOrEmpty(kind) && !ApprovalKinds.IsValid(kind))
                errors["kind"] = ["The kind must be 'vacation', 'cancellation' or 'transfer'."];

            if (errors.Count > 0) return TypedResults.ValidationProblem(errors);

            var result = await service.GetItemsAsync(accountantUserAccountId, chosenView, kind);

            if (result.Status == ApprovalStatus.Forbidden)
                return TypedResults.Problem(statusCode: 403, title: result.Message);

            return TypedResults.Ok(result.Value!);
        }).WithName("GetApprovals");

        group.MapPost("/{kind}/{id:int}/approve", async Task<Results<Ok<ApprovalResultDto>, NotFound, ValidationProblem, ProblemHttpResult>> (
            string kind,
            int id,
            ApprovalDecisionDto body,
            ApprovalService service) =>
        {
            if (!ApprovalKinds.IsValid(kind)) return TypedResults.NotFound();

            var result = await service.ApproveAsync(body.AccountantUserAccountId, kind, id);
            return Map(result);
        }).WithName("ApproveRequest");

        group.MapPost("/{kind}/{id:int}/reject", async Task<Results<Ok<ApprovalResultDto>, NotFound, ValidationProblem, ProblemHttpResult>> (
            string kind,
            int id,
            RejectApprovalDto body,
            ApprovalService service) =>
        {
            if (!ApprovalKinds.IsValid(kind)) return TypedResults.NotFound();

            var result = await service.RejectAsync(body.AccountantUserAccountId, kind, id, body.Reason);
            return Map(result);
        }).WithName("RejectRequest");
    }

    private static Results<Ok<ApprovalResultDto>, NotFound, ValidationProblem, ProblemHttpResult> Map(
        ApprovalResult<ApprovalResultDto> result)
    {
        switch (result.Status)
        {
            case ApprovalStatus.Ok:
                return TypedResults.Ok(result.Value!);
            case ApprovalStatus.NotFound:
                return TypedResults.NotFound();
            case ApprovalStatus.Forbidden:
                return TypedResults.Problem(statusCode: 403, title: result.Message);
            case ApprovalStatus.Conflict:
                return TypedResults.Problem(statusCode: 409, title: result.Message);
            default:
                var errors = result.Issues
                    .GroupBy(i => i.Code)
                    .ToDictionary(g => g.Key, g => g.Select(i => i.Message).ToArray());

                return TypedResults.ValidationProblem(errors);
        }
    }
}