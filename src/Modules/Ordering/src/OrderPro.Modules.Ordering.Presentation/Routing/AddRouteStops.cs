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
            Result<RouteStopResponse> result = await sender.Send(
                new AddRouteStopsCommand(routeId, request.OrderId, request.Sequence),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .Produces<Result<RouteStopResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Routing);
    }

    internal sealed record Request(Guid RouteId, Guid OrderId, int Sequence);
}
