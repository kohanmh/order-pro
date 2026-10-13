using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.Routing;
using OrderPro.Modules.Ordering.Application.Routing.Commands.AddRouteStops;

namespace OrderPro.Modules.Ordering.Presentation.Routing;

internal sealed class AddRouteStops : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("ordering/admin/routing/routes/{routeId:guid}/stops", async (
            Guid routeId,
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            IReadOnlyList<RouteStopRequest> stops =
            [
                .. (request.Stops ?? []).Select(stop =>
                    new RouteStopRequest(stop.OrderId, stop.Sequence > 0 ? stop.Sequence : null))
            ];

            Result<DeliveryRouteResponse> result = await sender.Send(
                new AddRouteStopsCommand(routeId, stops),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageRoutes)
        .Produces<Result<DeliveryRouteResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Routing);
    }

    internal sealed record Request(Guid RouteId, IReadOnlyList<Stop>? Stops);

    internal sealed record Stop(Guid OrderId, int Sequence);
}
