using MediatR;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Customers.Application.StoreCategories.Queries.SearchStoreCategories;

namespace OrderPro.Modules.Customers.Presentation.StoreCategories;

internal sealed class SearchStoreCategories : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("store-categories/search", async (
            string? query,
            int? limit,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<SearchStoreCategoryResponse>> result =
                await sender.Send(new SearchStoreCategoriesQuery(query ?? string.Empty, limit ?? 20), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .WithName("SearchStoreCategories")
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .Produces<Result<IReadOnlyList<SearchStoreCategoryResponse>>>(StatusCodes.Status200OK, "application/json")
        .WithTags(Tags.StoreCategories);
    }
}
