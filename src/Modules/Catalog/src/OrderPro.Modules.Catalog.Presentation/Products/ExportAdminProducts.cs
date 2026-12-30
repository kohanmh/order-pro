using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Catalog.Application.Products.Queries.ExportAdminProducts;

namespace OrderPro.Modules.Catalog.Presentation.Products;

internal sealed class ExportAdminProducts : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("catalog/admin/products/export", async (
            string? searchTerm,
            bool? hasImage,
            Guid? categoryId,
            Guid? brandId,
            Guid? taxRateId,
            bool? isActive,
            string? unit,
            string? categoryIds,
            string? sku,
            string? barcode,
            Guid? vendorId,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<ProductExportResponse>> result = await sender.Send(
                new ExportAdminProductsQuery(
                    searchTerm ?? string.Empty,
                    hasImage,
                    categoryId,
                    brandId,
                    taxRateId,
                    isActive,
                    unit,
                    categoryIds,
                    sku,
                    barcode,
                    vendorId),
                cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ExportProducts)
        .Produces(StatusCodes.Status403Forbidden)
        .Produces<Result<IReadOnlyList<ProductExportResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Products);

        app.MapPost("catalog/admin/products/export", async (
            AdminProductListBody request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<ProductExportResponse>> result = await sender.Send(
                new ExportAdminProductsQuery(
                    request.Search,
                    request.HasImage,
                    request.CategoryId,
                    request.BrandId,
                    request.TaxRateId,
                    request.IsActive,
                    request.Unit,
                    request.CategoryIdsText,
                    request.Sku,
                    request.Barcode,
                    request.VendorId),
                cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ExportProducts)
        .Produces(StatusCodes.Status403Forbidden)
        .Produces<Result<IReadOnlyList<ProductExportResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Products);
    }
}
