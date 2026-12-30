using System.Security.Claims;
using OrderPro.Modules.Inventory.Application.Lots.Commands.ReleaseReturnLot;

namespace OrderPro.Modules.Inventory.Presentation.Lots;

internal sealed class ReleaseReturnLot : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/admin/lots/{id:guid}/release-return", async (
            Guid id,
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid actorId))
            {
                return Results.Unauthorized();
            }

            Result result = await sender.Send(
                new ReleaseReturnLotCommand(
                    actorId,
                    id,
                    request.InspectionReference,
                    request.InspectionOutcome,
                    request.RowVersion,
                    request.IdempotencyKey),
                cancellationToken);
            return result.Match(() => Results.Ok(new { Id = id }), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageInventory)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Lots);
    }

    internal sealed class Request
    {
        public string InspectionReference { get; init; } = string.Empty;
        public string InspectionOutcome { get; init; } = string.Empty;
        public string RowVersion { get; init; } = string.Empty;
        public string IdempotencyKey { get; init; } = string.Empty;
    }
}
