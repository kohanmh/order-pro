using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Inventory.Application.Stocks;
using OrderPro.Modules.Inventory.Application.Stocks.Commands.TransferStock;

namespace OrderPro.Modules.Inventory.Presentation.Stocks;

internal sealed class TransferStock : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/admin/stock/transfer", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<InventoryOperationResponse> result = await sender.Send(
                new TransferStockCommand(
                    request.ProductId,
                    request.SourceWarehouseId,
                    request.DestinationWarehouseId,
                    request.Quantity,
                    request.IdempotencyKey,
                    request.CorrelationId),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageInventory)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Stocks);
    }

    internal sealed class Request
    {
        public Guid ProductId { get; init; }
        public Guid SourceWarehouseId { get; init; }
        public Guid DestinationWarehouseId { get; init; }
        public decimal Quantity { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
        public Guid CorrelationId { get; init; }
    }
}
