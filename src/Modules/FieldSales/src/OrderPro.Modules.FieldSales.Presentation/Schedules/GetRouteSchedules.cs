using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.FieldSales.Application.RouteSchedules.Queries.GetRouteSchedules;
using OrderPro.Modules.FieldSales.Application.Schedules;

namespace OrderPro.Modules.FieldSales.Presentation.Schedules;

internal sealed class GetRouteSchedules : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("fieldsales/admin/schedules", async (
            DateOnly? weekStart,
            DateOnly? weekEnd,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<RouteScheduleResponse>> result =
                await sender.Send(new GetRouteSchedulesQuery(weekStart, weekEnd), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ReadFieldSales)
        .Produces<Result<IReadOnlyList<RouteScheduleResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Schedules);
    }
}
