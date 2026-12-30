using OrderPro.Modules.Inventory.Application.Transfers;
using OrderPro.Modules.Inventory.Application.Transfers.Commands.DispatchStockTransfer;

namespace OrderPro.Modules.Inventory.Presentation.Transfers;

internal sealed class DispatchStockTransfer : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/admin/transfers/{id:guid}/dispatch", async (
            Guid id,
            DocumentRequest request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<StockTransferResponse> result = await sender.Send(
                new DispatchStockTransferCommand(id, request.RowVersion, request.IdempotencyKey),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageInventory)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Transfers);
    }
}
