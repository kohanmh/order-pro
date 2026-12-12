using OrderPro.Modules.Inventory.Application.PurchaseReceipts.Queries.GetPurchaseReceipt;

namespace OrderPro.Modules.Inventory.Presentation.PurchaseReceipts;

internal sealed class GetPurchaseReceipt : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("inventory/admin/purchase-receipts/{id:guid}", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PurchaseReceiptDetailResponse> result =
                await sender.Send(new GetPurchaseReceiptQuery(id), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetWarehouses)
        .Produces<Result<PurchaseReceiptDetailResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.PurchaseReceipts);
    }
}
