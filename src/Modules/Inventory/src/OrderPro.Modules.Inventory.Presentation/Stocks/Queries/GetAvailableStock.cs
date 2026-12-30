using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetAvailableStock;

namespace OrderPro.Modules.Inventory.Presentation.Stocks;

internal sealed class GetAvailableStock : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/available", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<AvailableStockResponse> result =
                await sender.Send(new GetAvailableStockQuery(request.ProductId, request.WarehouseId), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetWarehouses)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Stocks);
    }

    internal sealed class Request
    {
        public Guid ProductId { get; init; }
        public Guid WarehouseId { get; init; }
    }
}
