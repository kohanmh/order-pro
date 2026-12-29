using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Catalog.Domain.Products.ProductImages;
using OrderPro.Modules.Catalog.Infrastructure.Database;

namespace OrderPro.Modules.Catalog.Infrastructure.Products;

internal sealed class ProductImageRepository(CommandRepositoryContext<CatalogDbContext> session)
    : GenericCommandRepository<ProductImage, Guid, CatalogDbContext>(session), IProductImageRepository
{
    public Task<ProductImage?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        FirstRelatedAsync<ProductImage>(x => x.Id == id && !x.IsArchived, cancellationToken);

    public void Insert(ProductImage image) => Add(image);

    public void SetOriginalRowVersion(ProductImage image, byte[] rowVersion) =>
        SetOriginalValue(image, x => x.RowVersion, rowVersion);
}
