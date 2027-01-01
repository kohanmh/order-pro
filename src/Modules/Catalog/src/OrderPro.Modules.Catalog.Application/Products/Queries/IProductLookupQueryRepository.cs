using OrderPro.Modules.Catalog.Application.Products.Queries.GetActiveOwnedProducts;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProductLookups;

namespace OrderPro.Modules.Catalog.Application.Products.Queries;

internal interface IProductLookupQueryRepository : IQueryRepository
{
    Task<IReadOnlyList<OwnedProductResponse>> GetActiveOwnedProductsAsync(Guid[] vendorIds, CancellationToken cancellationToken);
    Task<List<ProductLookupItemResponse>> GetProductLookupsAsync(Guid[] ids, CancellationToken cancellationToken);

    Task<Guid[]> GetProductsWithoutCategoryAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<ProductSearchRow>> SearchAsync(ProductSearchFilter filter, CancellationToken cancellationToken);

    Task<IReadOnlyList<ProductLookupRow>> LookupAsync(Guid[] ids, CancellationToken cancellationToken);
}

internal sealed record ProductSearchFilter(
    string? Search,
    Guid? VendorId,
    Guid? BrandId,
    Guid? CategoryId,
    DateTime? CreatedAt,
    Guid? Id,
    int Take,
    int CategoryRestricted,
    Guid[] CategoryIds,
    int VisitorRestricted,
    Guid[] VisitorProductIds);

internal sealed record ProductSearchRow(
    Guid Id,
    string Name,
    string? Sku,
    string? Barcode,
    Guid? VendorId,
    Guid? BrandId,
    string? BrandName,
    int PiecesPerCarton,
    DateTime CreatedAtUtc,
    string? ImagePath);

internal sealed record ProductLookupRow(
    Guid Id,
    string Name,
    string Sku,
    string Barcode,
    decimal BasePrice,
    string? Unit,
    Guid? VendorId,
    Guid? BrandId,
    string? BrandName,
    int PiecesPerCarton,
    bool IsActive,
    string? ImagePath);
