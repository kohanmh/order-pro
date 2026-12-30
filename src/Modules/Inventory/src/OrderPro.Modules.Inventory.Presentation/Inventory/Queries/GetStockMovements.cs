using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Inventory.Application.Movements.Queries.GetStockMovements;

namespace OrderPro.Modules.Inventory.Presentation.Inventory;

internal sealed class GetStockMovements : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("inventory/admin/movements", async (
            int page,
            int pageSize,
            Guid? stockId,
            Guid? productId,
            Guid? warehouseId,
            string? movementType,
            DateTime? fromUtc,
            DateTime? toUtc,
            string? searchTerm,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedResult<StockMovementResponse>> result =
                await sender.Send(
                    new GetStockMovementsQuery(
                        page,
                        pageSize,
                        stockId,
                        productId,
                        warehouseId,
                        movementType,
                        fromUtc,
                        toUtc,
                        searchTerm ?? string.Empty),
                    cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetWarehouses)
        .Produces<Result<PaginatedResult<StockMovementResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Movements);
    }
}
