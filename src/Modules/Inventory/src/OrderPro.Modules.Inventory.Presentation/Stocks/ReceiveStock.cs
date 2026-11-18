using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Inventory.Application.Stocks;
using OrderPro.Modules.Inventory.Application.Stocks.Commands.ReceiveStock;

namespace OrderPro.Modules.Inventory.Presentation.Stocks;

internal sealed class ReceiveStock : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/admin/stock/receipt", async (
            StockOperationRequest request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<InventoryOperationResponse> result = await sender.Send(
                new ReceiveStockCommand(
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
