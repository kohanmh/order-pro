using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetAdminProducts;

namespace OrderPro.Modules.Catalog.Presentation.Products;

internal sealed class QueryAdminProducts : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("catalog/admin/products/query", async (
            AdminProductListBody request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedResult<ProductAdminResponse>> result = await sender.Send(
                new GetAdminProductsQuery(
                    request.Page,
                    request.PageSize,
                    request.Search,
                    request.HasImage,
                    request.CategoryId,
                    request.BrandId,
                    request.TaxRateId,
                    request.IsActive,
                    request.Unit,
                    request.CategoryIdsText,
                    request.SortBy,
                    request.SortDirection,
                    request.Sku,
                    request.Barcode,
                    request.VendorId),
                cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ReadProducts)
        .Produces(StatusCodes.Status403Forbidden)
        .Produces<Result<PaginatedResult<ProductAdminResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Products);
    }
}
