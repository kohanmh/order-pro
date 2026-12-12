using System.Security.Claims;
using OrderPro.Modules.Inventory.Application.Transfers;
using OrderPro.Modules.Inventory.Application.Transfers.Commands.CreateStockTransfer;

namespace OrderPro.Modules.Inventory.Presentation.Transfers;

internal sealed class CreateStockTransfer : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/admin/transfers", async (
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid actorId))
            {
                return Results.Unauthorized();
            }

            Result<StockTransferResponse> result = await sender.Send(
                new CreateStockTransferCommand(
                    actorId,
                    request.TransferNumber,
                    request.SourceWarehouseId,
                    request.DestinationWarehouseId,
                    request.Lines ?? [],
                    request.IdempotencyKey),
                cancellationToken);
            return result.Match(
                transfer => Results.Created($"/inventory/admin/transfers/{transfer.Id}", transfer),
                ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageInventory)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Transfers);
    }

    internal sealed class Request
    {
        public string TransferNumber { get; init; } = string.Empty;
        public Guid SourceWarehouseId { get; init; }
        public Guid DestinationWarehouseId { get; init; }
        public IReadOnlyList<StockTransferLineRequest>? Lines { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
    }
}
