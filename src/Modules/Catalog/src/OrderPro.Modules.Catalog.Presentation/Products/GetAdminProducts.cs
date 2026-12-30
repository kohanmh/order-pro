using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetAdminProducts;

namespace OrderPro.Modules.Catalog.Presentation.Products;

internal sealed class GetAdminProducts : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("catalog/admin/products", async (
            int page,
            int pageSize,
            string? searchTerm,
            bool? hasImage,
            Guid? categoryId,
            Guid? brandId,
            Guid? taxRateId,
            bool? isActive,
            string? unit,
            string? categoryIds,
            string? sortBy,
            string? sortDirection,
            string? sku,
            string? barcode,
            Guid? vendorId,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var query = new GetAdminProductsQuery(
                Page: page,
                PageSize: pageSize,
                searchTerm ?? string.Empty,
                hasImage,
                categoryId,
                brandId,
                taxRateId,
                isActive,
                unit,
                categoryIds,
                sortBy,
                sortDirection,
                sku,
                barcode,
                vendorId);

            Result<PaginatedResult<ProductAdminResponse>> result =
                await sender.Send(query, cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ReadProducts)
        .Produces(StatusCodes.Status403Forbidden)
        .Produces<Result<PaginatedResult<ProductAdminResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Products);
    }
}
