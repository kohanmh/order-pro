namespace OrderPro.Modules.Catalog.Domain.Products.ProductImages;

public interface IProductImageRepository
{
    Task<ProductImage?> GetAsync(Guid id, CancellationToken cancellationToken = default);
    void Insert(ProductImage image);
    void SetOriginalRowVersion(ProductImage image, byte[] rowVersion);
}
