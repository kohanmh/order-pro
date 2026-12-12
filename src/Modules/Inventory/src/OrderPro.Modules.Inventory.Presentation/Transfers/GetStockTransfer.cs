using OrderPro.Modules.Inventory.Application.Transfers.Queries.GetStockTransfer;

namespace OrderPro.Modules.Inventory.Presentation.Transfers;

internal sealed class GetStockTransfer : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("inventory/admin/transfers/{id:guid}", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<StockTransferDetailResponse> result =
                await sender.Send(new GetStockTransferQuery(id), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetWarehouses)
        .Produces<Result<StockTransferDetailResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Transfers);
    }
}
