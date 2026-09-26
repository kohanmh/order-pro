using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Catalog.Application.Products.Queries.SearchProducts;

namespace OrderPro.Modules.Catalog.Presentation.Products;

internal sealed class SearchProducts : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("catalog/products/search", async (
            string? query,
            int? limit,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<SearchProductResponse>> result =
                await sender.Send(new SearchProductsQuery(query ?? string.Empty, limit ?? 20), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .WithName("SearchProducts")
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .Produces<Result<IReadOnlyList<SearchProductResponse>>>(StatusCodes.Status200OK, "application/json")
        .WithTags(Tags.Products);
    }
}
