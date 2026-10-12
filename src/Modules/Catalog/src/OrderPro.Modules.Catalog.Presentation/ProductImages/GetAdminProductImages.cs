using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.Application.ProductImages.Queries.GetAdminProductImages;

namespace OrderPro.Modules.Catalog.Presentation.ProductImages;

internal sealed class GetAdminProductImages : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("catalog/admin/product-images", async (
            int page,
            int pageSize,
            string? searchTerm,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var query = new GetAdminProductImagesQuery(Page: page, PageSize: pageSize, searchTerm ?? string.Empty);

            Result<PaginatedResult<ProductImageAdminResponse>> result =
                await sender.Send(query, cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ReadProductImages)
        .Produces(StatusCodes.Status403Forbidden)
        .Produces<Result<PaginatedResult<ProductImageAdminResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.ProductImages);
    }
}
