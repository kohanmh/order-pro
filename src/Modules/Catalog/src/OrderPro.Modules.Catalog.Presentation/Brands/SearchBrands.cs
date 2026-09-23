using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Catalog.Application.Brands.Queries.SearchBrands;

namespace OrderPro.Modules.Catalog.Presentation.Brands;

internal sealed class SearchBrands : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("catalog/brands/search", async (
            string? query,
            int? limit,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<SearchBrandResponse>> result =
                await sender.Send(new SearchBrandsQuery(query ?? string.Empty, limit ?? 20), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .WithName("SearchBrands")
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .Produces<Result<IReadOnlyList<SearchBrandResponse>>>(StatusCodes.Status200OK, "application/json")
        .WithTags(Tags.Brands);
    }
}
