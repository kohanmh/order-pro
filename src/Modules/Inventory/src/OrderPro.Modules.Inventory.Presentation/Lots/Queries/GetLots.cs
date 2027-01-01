using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Inventory.Application.Lots.Queries.GetLots;

namespace OrderPro.Modules.Inventory.Presentation.Lots;

internal sealed class GetLots : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("inventory/admin/lots", async (
            int page,
            int pageSize,
            Guid? warehouseId,
            Guid? productId,
            string? status,
            string? searchTerm,
            DateTime? expiresFromUtc,
            DateTime? expiresToUtc,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedResult<InventoryLotResponse>> result =
                await sender.Send(
                    new GetLotsQuery(page, pageSize, warehouseId, productId, status, searchTerm ?? string.Empty, expiresFromUtc, expiresToUtc),
                    cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetWarehouses)
        .Produces<Result<PaginatedResult<InventoryLotResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Lots);
    }
}
