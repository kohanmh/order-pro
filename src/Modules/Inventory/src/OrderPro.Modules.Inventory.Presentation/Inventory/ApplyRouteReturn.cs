using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Inventory.Application.RouteReturns.Commands.ApplyRouteReturn;

namespace OrderPro.Modules.Inventory.Presentation.Inventory;

internal sealed class ApplyRouteReturn : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/admin/route-returns", async (
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid actorId))
            {
                return Results.Unauthorized();
            }

            Result<RouteReturnReceiptResponse> result = await sender.Send(
                new ApplyRouteReturnCommand(
                    actorId,
                    request.RouteId,
                    request.ShipmentItemId,
                    request.ReservationId,
                    request.LotNumberSnapshot,
                    request.SellableQuantity,
                    request.DamagedQuantity,
                    request.IdempotencyKey),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageInventory)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.RouteReturns);
    }

    internal sealed class Request
    {
        public Guid RouteId { get; init; }
        public Guid ShipmentItemId { get; init; }
        public Guid ReservationId { get; init; }
        public string LotNumberSnapshot { get; init; } = string.Empty;
        public decimal SellableQuantity { get; init; }
        public decimal DamagedQuantity { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
    }
}
