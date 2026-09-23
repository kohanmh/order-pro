using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Catalog.Application.Categories.Queries.GetAllCategories;

namespace OrderPro.Modules.Catalog.Presentation.Categories;

internal sealed class GetAllCategories : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("catalog/categories/all", async (
            Guid? parentId,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<AllCategoryResponse>> result =
                await sender.Send(new GetAllCategoriesQuery(parentId), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .WithName("GetAllCategories")
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .Produces<Result<IReadOnlyList<AllCategoryResponse>>>(StatusCodes.Status200OK, "application/json")
        .WithTags(Tags.Categories);
    }
}
