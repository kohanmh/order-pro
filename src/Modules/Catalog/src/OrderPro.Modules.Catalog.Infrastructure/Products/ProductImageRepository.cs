using OrderPro.Modules.Catalog.Domain.Products.ProductImages;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Catalog.Infrastructure.Database;

namespace OrderPro.Modules.Catalog.Infrastructure.Products;

internal sealed class ProductImageRepository(CatalogDbContext context) : IProductImageRepository
{
    public Task<ProductImage?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.ProductImages.FirstOrDefaultAsync(x => x.Id == id && !x.IsArchived, cancellationToken);

    public void Insert(ProductImage image) => context.ProductImages.Add(image);

    public void SetOriginalRowVersion(ProductImage image, byte[] rowVersion) =>
        context.Entry(image).Property(x => x.RowVersion).OriginalValue = rowVersion;
}
