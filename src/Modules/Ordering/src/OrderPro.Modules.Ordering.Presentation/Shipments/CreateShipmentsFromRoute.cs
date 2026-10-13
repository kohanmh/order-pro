using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.Shipments.Commands.CreateShipmentsFromRoute;

namespace OrderPro.Modules.Ordering.Presentation.Shipments;

internal sealed class CreateShipmentsFromRoute : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("ordering/admin/routing/routes/{routeId:guid}/shipments", async (
            Guid routeId,
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetTrustedId(claims, out Guid actorId))
            {
                return Results.Unauthorized();
            }

            Result<CreateShipmentsFromRouteResponse> result = await sender.Send(
                new CreateShipmentsFromRouteCommand(
                    actorId,
                    routeId,
                    request.WarehouseCode ?? "ROUTE",
                    request.WarehouseId,
                    request.IdempotencyKey),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageShipments)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Shipments);
    }

    internal sealed class Request
    {
        public string? WarehouseCode { get; init; }
        public Guid? WarehouseId { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
    }
}
