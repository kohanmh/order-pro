using System.Security.Claims;
using OrderPro.Modules.Inventory.Application.PurchaseReceipts;
using OrderPro.Modules.Inventory.Application.PurchaseReceipts.Commands.CreatePurchaseReceipt;

namespace OrderPro.Modules.Inventory.Presentation.PurchaseReceipts;

internal sealed class CreatePurchaseReceipt : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/admin/purchase-receipts", async (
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
                new CreatePurchaseReceiptCommand(
                    actorId,
                    request.ReceiptNumber,
                    request.WarehouseId,
                    request.VendorBranchId,
                    request.SupplierDocumentNumber,
                    request.ReceivedAtUtc,
                    request.Lines ?? [],
                    request.IdempotencyKey),
                cancellationToken);
            return result.Match(
                receipt => Results.Created($"/inventory/admin/purchase-receipts/{receipt.Id}", receipt),
                ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageInventory)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.PurchaseReceipts);
    }

    internal sealed class Request
    {
        public string ReceiptNumber { get; init; } = string.Empty;
        public Guid WarehouseId { get; init; }
        public Guid VendorBranchId { get; init; }
        public string SupplierDocumentNumber { get; init; } = string.Empty;
        public DateTime ReceivedAtUtc { get; init; }
        public IReadOnlyList<PurchaseReceiptLineRequest>? Lines { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
    }
}
