using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.Routing;
using OrderPro.Modules.Ordering.Application.Routing.Commands.RemoveRouteStop;
using Microsoft.AspNetCore.Mvc;

namespace OrderPro.Modules.Ordering.Presentation.Routing;

internal sealed class RemoveRouteStop : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapDelete(
        "ordering/admin/routing/routes/{routeId:guid}/stops/{stopId:guid}",
        async (
            Guid routeId,
            Guid stopId,
            [FromHeader(Name = "Idempotency-Key")] string idempotencyKey,
            [FromServices] ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<DeliveryRouteResponse> result = await sender.Send(
                new RemoveRouteStopCommand(
                    routeId,
                    stopId,
                    idempotencyKey),
                cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageRoutes)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Routing);
    }

    internal sealed record Request(string IdempotencyKey);
}