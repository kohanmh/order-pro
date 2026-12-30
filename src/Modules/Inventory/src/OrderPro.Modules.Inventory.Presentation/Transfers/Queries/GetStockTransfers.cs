using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Inventory.Application.Transfers;
using OrderPro.Modules.Inventory.Application.Transfers.Queries.GetStockTransfers;

namespace OrderPro.Modules.Inventory.Presentation.Transfers;

internal sealed class GetStockTransfers : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("inventory/admin/transfers", async (
            int page,
            int pageSize,
            string? status,
            Guid? warehouseId,
            string? searchTerm,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedResult<StockTransferResponse>> result =
                await sender.Send(
                    new GetStockTransfersQuery(page, pageSize, status, warehouseId, searchTerm ?? string.Empty),
                    cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetWarehouses)
        .Produces<Result<PaginatedResult<StockTransferResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Transfers);
    }
}
