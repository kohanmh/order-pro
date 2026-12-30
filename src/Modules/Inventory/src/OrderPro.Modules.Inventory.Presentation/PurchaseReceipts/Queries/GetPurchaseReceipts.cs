using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Inventory.Application.PurchaseReceipts;
using OrderPro.Modules.Inventory.Application.PurchaseReceipts.Queries.GetPurchaseReceipts;

namespace OrderPro.Modules.Inventory.Presentation.PurchaseReceipts;

internal sealed class GetPurchaseReceipts : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("inventory/admin/purchase-receipts", async (
            int page,
            int pageSize,
            string? status,
            Guid? warehouseId,
            string? searchTerm,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedResult<PurchaseReceiptResponse>> result =
                await sender.Send(
                    new GetPurchaseReceiptsQuery(page, pageSize, status, warehouseId, searchTerm ?? string.Empty),
                    cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetWarehouses)
        .Produces<Result<PaginatedResult<PurchaseReceiptResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.PurchaseReceipts);
    }
}
