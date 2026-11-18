using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetAvailableStock;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetBulkAvailableStock;

namespace OrderPro.Modules.Inventory.Presentation.Stocks;

internal sealed class GetBulkAvailableStock : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/admin/available/bulk", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<AvailableStockResponse>> result = await sender.Send(
                new GetBulkAvailableStockQuery(request.Items ?? []),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetWarehouses)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Stocks);
    }

    internal sealed class Request
    {
        public IReadOnlyList<BulkAvailableStockItem>? Items { get; init; }
    }
}
