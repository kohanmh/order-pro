using OrderPro.Modules.Inventory.Application.CycleCounts.Queries.GetCycleCount;

namespace OrderPro.Modules.Inventory.Presentation.CycleCounts;

internal sealed class GetCycleCount : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("inventory/admin/cycle-counts/{id:guid}", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<CycleCountDetailResponse> result =
                await sender.Send(new GetCycleCountQuery(id), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetWarehouses)
        .Produces<Result<CycleCountDetailResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.CycleCounts);
    }
}
