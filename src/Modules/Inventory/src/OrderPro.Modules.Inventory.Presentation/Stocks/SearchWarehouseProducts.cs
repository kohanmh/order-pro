using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.SearchWarehouseProducts;

namespace OrderPro.Modules.Inventory.Presentation.Stocks;

internal sealed class SearchWarehouseProducts : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("inventory/admin/stocks/search", async (
            [AsParameters] Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<SearchWarehouseProductsResponse> result = await sender.Send(
                new SearchWarehouseProductsQuery(
                    request.WarehouseId ?? Guid.Empty,
                    request.Q ?? "",
                    request.All,
                    request.Limit ?? 20,
                    request.Cursor),
                cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetWarehouses)
        .Produces<Result<SearchWarehouseProductsResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Stocks);
    }

    internal sealed record Request(
        Guid? WarehouseId = null,
        string? Q = null,
        bool All = false,
        int? Limit = null,
        string? Cursor = null);
}
