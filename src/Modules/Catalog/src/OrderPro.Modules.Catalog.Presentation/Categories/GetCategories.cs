using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.Application.Categories.Queries.GetCategories;

namespace OrderPro.Modules.Catalog.Presentation.Categories;

internal sealed class GetCategories : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("catalog/categories", async (
            [AsParameters] GetCategoriesRequest request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var query = new GetCategoriesQuery(
                Page: request.Page,
                PageSize: request.PageSize ?? 10,
                SearchTerm: request.SearchTerm ?? "");

            Result<PaginatedResult<CategoryItemResponse>> result =
                await sender.Send(query, cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerCatalogRead)
        .Produces<Result<PaginatedResult<CategoryItemResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Categories);
    }
}

internal sealed class GetCategoriesRequest
{
    public int Page { get; init; } = 1;
    public int? PageSize { get; init; } = 10;
    public string? SearchTerm { get; init; }
}