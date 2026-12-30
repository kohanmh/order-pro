using System.Security.Claims;
using OrderPro.Modules.Inventory.Application.CycleCounts;
using OrderPro.Modules.Inventory.Application.CycleCounts.Commands.CreateCycleCount;

namespace OrderPro.Modules.Inventory.Presentation.CycleCounts;

internal sealed class CreateCycleCount : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/admin/cycle-counts", async (
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid actorId))
            {
                return Results.Unauthorized();
            }

            Result<CycleCountResponse> result = await sender.Send(
                new CreateCycleCountCommand(
                    actorId,
                    request.CountNumber,
                    request.WarehouseId,
                    request.CountedAtUtc,
                    request.Lines ?? [],
                    request.IdempotencyKey),
                cancellationToken);
            return result.Match(
                count => Results.Created($"/inventory/admin/cycle-counts/{count.Id}", count),
                ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageInventory)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.CycleCounts);
    }

    internal sealed class Request
    {
        public string CountNumber { get; init; } = string.Empty;
        public Guid WarehouseId { get; init; }
        public DateTime CountedAtUtc { get; init; }
        public IReadOnlyList<CycleCountLineRequest>? Lines { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
    }
}
