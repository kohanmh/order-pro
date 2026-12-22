using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Inventory.Application.CycleCounts;
using OrderPro.Modules.Inventory.Application.CycleCounts.Queries.GetCycleCounts;

namespace OrderPro.Modules.Inventory.Presentation.CycleCounts;

internal sealed class GetCycleCounts : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("inventory/admin/cycle-counts", async (
            int page,
            int pageSize,
            string? status,
            Guid? warehouseId,
            string? searchTerm,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedResult<CycleCountResponse>> result =
                await sender.Send(
                    new GetCycleCountsQuery(page, pageSize, status, warehouseId, searchTerm ?? string.Empty),
                    cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetWarehouses)
        .Produces<Result<PaginatedResult<CycleCountResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.CycleCounts);
    }
}
