using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Inventory.Application.Movements.Queries.GetInventoryOperations;

namespace OrderPro.Modules.Inventory.Presentation.Inventory;

internal sealed class GetInventoryOperations : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("inventory/admin/operations", async (
            int page,
            int pageSize,
            string? searchTerm,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedResult<InventoryOperationItemResponse>> result =
                await sender.Send(
                    new GetInventoryOperationsQuery(page, pageSize, searchTerm ?? string.Empty),
                    cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetWarehouses)
        .Produces<Result<PaginatedResult<InventoryOperationItemResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Operations);
    }
}
