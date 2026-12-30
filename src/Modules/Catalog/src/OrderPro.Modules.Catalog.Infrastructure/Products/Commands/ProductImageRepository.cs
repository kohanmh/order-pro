using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Catalog.Domain.Products.ProductImages;
using OrderPro.Modules.Catalog.Infrastructure.Database;

namespace OrderPro.Modules.Catalog.Infrastructure.Products;

internal sealed class ProductImageRepository(CommandRepositoryContext<CatalogDbContext> session)
    : GenericCommandRepository<ProductImage, Guid, CatalogDbContext>(session), IProductImageCommandRepository
{
    public override Task<ProductImage?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        FirstRelatedAsync<ProductImage>(x => x.Id == id && !x.IsArchived, cancellationToken);


    public void SetOriginalRowVersion(ProductImage image, byte[] rowVersion) =>
        SetOriginalValue(image, x => x.RowVersion, rowVersion);
}
