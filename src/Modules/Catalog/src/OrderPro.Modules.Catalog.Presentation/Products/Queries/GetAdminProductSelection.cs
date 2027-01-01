using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetAdminProductSelection;

namespace OrderPro.Modules.Catalog.Presentation.Products;

internal sealed class GetAdminProductSelection : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("catalog/admin/products/selection", async (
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
            Result<IReadOnlyList<ProductSelectionResponse>> result = await sender.Send(
                new GetAdminProductSelectionQuery(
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
        .RequireAuthorization(Permissions.ReadProducts)
        .Produces(StatusCodes.Status403Forbidden)
        .Produces<Result<IReadOnlyList<ProductSelectionResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Products);

        app.MapPost("catalog/admin/products/selection", async (
            AdminProductListBody request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<ProductSelectionResponse>> result = await sender.Send(
                new GetAdminProductSelectionQuery(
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
        .RequireAuthorization(Permissions.ReadProducts)
        .Produces(StatusCodes.Status403Forbidden)
        .Produces<Result<IReadOnlyList<ProductSelectionResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Products);
    }
}
