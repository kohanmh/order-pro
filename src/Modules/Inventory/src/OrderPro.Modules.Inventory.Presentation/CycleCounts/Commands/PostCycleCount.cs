using OrderPro.Modules.Inventory.Application.CycleCounts;
using OrderPro.Modules.Inventory.Application.CycleCounts.Commands.PostCycleCount;

namespace OrderPro.Modules.Inventory.Presentation.CycleCounts;

internal sealed class PostCycleCount : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/admin/cycle-counts/{id:guid}/post", async (
            Guid id,
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<CycleCountResponse> result = await sender.Send(
                new PostCycleCountCommand(id, request.RowVersion, request.IdempotencyKey),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageInventory)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.CycleCounts);
    }

    internal sealed class Request
    {
        public string RowVersion { get; init; } = string.Empty;
        public string IdempotencyKey { get; init; } = string.Empty;
    }
}
