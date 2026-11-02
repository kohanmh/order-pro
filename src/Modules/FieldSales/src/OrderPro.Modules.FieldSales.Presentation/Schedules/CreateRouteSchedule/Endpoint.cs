using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.FieldSales.Application.RouteSchedules.Commands.Create;
using OrderPro.Modules.FieldSales.Application.Schedules;

namespace OrderPro.Modules.FieldSales.Presentation.Schedules.CreateRouteSchedule;

internal sealed class Endpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("fieldsales/admin/schedules", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<RouteScheduleResponse> result = await sender.Send(
                new CreateRouteScheduleCommand(
                    request.RouteId,
                    request.VisitorId,
                    request.Weekday,
                    request.CycleWeeks,
                    request.CycleOffset,
                    request.IsRecurring,
                    request.StartDate,
                    request.EndDate,
                    request.IsActive),
                cancellationToken);
            return result.Match(
                schedule => Results.Created($"/fieldsales/admin/schedules/{schedule.Id}", schedule),
                ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageFieldSales)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Schedules);
    }
}
