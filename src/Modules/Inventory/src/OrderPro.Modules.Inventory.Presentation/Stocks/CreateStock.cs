using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Inventory.Application.Stocks.Commands.CreateStock;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStocks;

namespace OrderPro.Modules.Inventory.Presentation.Stocks;

internal sealed class CreateStock : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/admin/stocks", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<StockAdminResponse> result = await sender.Send(
                new CreateStockCommand(
                    request.ProductId,
                    request.WarehouseId,
                    request.OpeningQuantity,
                    request.QuarantinedQuantity,
                    request.IdempotencyKey,
                    request.CorrelationId),
                cancellationToken);
            return result.Match(
                stock => Results.Created($"/inventory/admin/stocks/{stock.Id}", stock),
                ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageInventory)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Stocks);
    }

    internal sealed class Request
    {
        public Guid ProductId { get; init; }
        public Guid WarehouseId { get; init; }
        public decimal OpeningQuantity { get; init; }
        public decimal QuarantinedQuantity { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
        public Guid CorrelationId { get; init; }
    }
}
