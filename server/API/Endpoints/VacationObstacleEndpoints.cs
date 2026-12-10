using Infra.Dtos;
using Infra.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Service;

namespace API.Endpoints;

public static class VacationObstacleEndpoints
{
    public static void MapVacationObstacleEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/vacation-obstacles")
            .WithTags("VacationObstacles")
            .RequireAuthorization(new AuthorizeAttribute { Roles = Roles.Accountant });

        group.MapGet("/{vacationRequestId:int}", async Task<Results<
            Ok<List<VacationObstacleDayDto>>,
            NotFound>> (
            int vacationRequestId,
            VacationObstacleService service) =>
        {
            var days = await service.GetDaysAsync(vacationRequestId);
            return days is null ? TypedResults.NotFound() : TypedResults.Ok(days);
        }).WithName("GetVacationObstacleDays");

        group.MapPost("/", async Task<Results<
            Ok<List<VacationObstacleDayDto>>,
            NotFound,
            ProblemHttpResult,
            ValidationProblem>> (
            RegisterVacationObstacleDto request,
            VacationObstacleService service) =>
        {
            var result = await service.RegisterAsync(request);
            return result.Status switch
            {
                VacationObstacleStatus.Registered => TypedResults.Ok(result.Days),
                VacationObstacleStatus.VacationRequestNotFound => TypedResults.NotFound(),
                VacationObstacleStatus.VacationNotApproved =>
                    TypedResults.Problem(
                        statusCode: StatusCodes.Status409Conflict,
                        title: "Holiday obstacles can only be registered for approved vacation."),
                VacationObstacleStatus.Conflict =>
                    TypedResults.Problem(
                        statusCode: StatusCodes.Status409Conflict,
                        title: "One or more dates were registered at the same time. Try again."),
                _ => TypedResults.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["request"] = ["Check the selected dates and obstacle options. 'Other' requires a reason."]
                })
            };
        }).WithName("RegisterVacationObstacle");
    }
}
