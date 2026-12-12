using OrderPro.Modules.Inventory.Application.Stocks;
using OrderPro.Modules.Inventory.Application.Stocks.Commands.AdjustStock;

namespace OrderPro.Modules.Inventory.Presentation.Stocks;

internal sealed class AdjustStock : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/admin/stock/adjust", async (
            StockOperationRequest request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<InventoryOperationResponse> result = await sender.Send(
                new AdjustStockCommand(
                    request.ProductId, request.WarehouseId, request.Quantity,
                    request.IdempotencyKey, request.CorrelationId, request.RowVersion),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageInventory)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Stocks);
    }
}
