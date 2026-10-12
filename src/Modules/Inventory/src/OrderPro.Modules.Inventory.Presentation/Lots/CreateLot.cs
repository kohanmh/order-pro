using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Inventory.Application.Lots.Commands.CreateLot;
using OrderPro.Modules.Inventory.Application.Lots.Queries.GetLots;

namespace OrderPro.Modules.Inventory.Presentation.Lots;

internal sealed class CreateLot : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/admin/lots", async (
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid actorId))
            {
                return Results.Unauthorized();
            }

            Result<InventoryLotResponse> result = await sender.Send(
                new CreateLotCommand(
                    actorId,
                    request.ProductId,
                    request.WarehouseId,
                    request.LotNumber,
                    request.ManufacturedAt,
                    request.ExpiresAt,
                    request.OpeningQuantity,
                    request.UnitCost,
                    request.SupplierReference,
                    request.IdempotencyKey),
                cancellationToken);
            return result.Match(
                lot => Results.Created($"/inventory/admin/lots/{lot.Id}", lot),
                ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageInventory)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Lots);
    }

    internal sealed class Request
    {
        public Guid ProductId { get; init; }
        public Guid WarehouseId { get; init; }
        public string LotNumber { get; init; } = string.Empty;
        public DateOnly? ManufacturedAt { get; init; }
        public DateOnly? ExpiresAt { get; init; }
        public decimal OpeningQuantity { get; init; }
        public decimal UnitCost { get; init; }
        public string SupplierReference { get; init; } = string.Empty;
        public string IdempotencyKey { get; init; } = string.Empty;
    }
}
