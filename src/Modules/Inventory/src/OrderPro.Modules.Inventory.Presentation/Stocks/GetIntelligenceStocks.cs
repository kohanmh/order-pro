using OrderPro.Modules.Inventory.Application.Intelligence.Queries.GetIntelligenceStocks;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStocks;

namespace OrderPro.Modules.Inventory.Presentation.Stocks;

internal sealed class GetIntelligenceStocks : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("inventory/intelligence/stocks", async (
            Guid? warehouseId,
            Guid? productId,
            string? searchTerm,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<StockAdminResponse>> result =
                await sender.Send(
                    new GetIntelligenceStocksQuery(warehouseId, productId, searchTerm ?? string.Empty),
                    cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetWarehouses)
        .Produces<Result<IReadOnlyList<StockAdminResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Intelligence);
    }
}
