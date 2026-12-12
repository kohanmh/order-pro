using System.Security.Claims;
using OrderPro.Modules.Inventory.Application.PurchaseReceipts;
using OrderPro.Modules.Inventory.Application.PurchaseReceipts.Commands.PostPurchaseReceipt;

namespace OrderPro.Modules.Inventory.Presentation.PurchaseReceipts;

internal sealed class PostPurchaseReceipt : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/admin/purchase-receipts/{id:guid}/post", async (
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

            Result<PurchaseReceiptResponse> result = await sender.Send(
                new PostPurchaseReceiptCommand(actorId, id, request.RowVersion, request.IdempotencyKey),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageInventory)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.PurchaseReceipts);
    }

    internal sealed class Request
    {
        public string RowVersion { get; init; } = string.Empty;
        public string IdempotencyKey { get; init; } = string.Empty;
    }
}
