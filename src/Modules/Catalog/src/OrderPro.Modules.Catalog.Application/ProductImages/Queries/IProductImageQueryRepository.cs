using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;
using OrderPro.Modules.Catalog.Application.ProductImages.Queries.GetAdminProductImage;
using OrderPro.Modules.Catalog.Application.ProductImages.Queries.GetAdminProductImages;
using OrderPro.Modules.Catalog.Application.ProductImages.Queries.Shared;

namespace OrderPro.Modules.Catalog.Application.ProductImages.Queries;

internal interface IProductImageQueryRepository : IQueryRepository
{
    Task<(int TotalCount, List<ProductImageAdminRow> Items)> GetAdminProductImagesAsync(string term, int page, int pageSize, CancellationToken cancellationToken);

    Task<ProductImageAdminRow?> GetAdminProductImageAsync(Guid id, CancellationToken cancellationToken);

    Task<bool> ProductExistsAsync(Guid productId, CancellationToken cancellationToken);

    Task<(int TotalCount, IReadOnlyList<ProductImageAdminRow> Items)> GetProductImagesAsync(
        Guid productId, string term, int page, int pageSize, CancellationToken cancellationToken);
}
