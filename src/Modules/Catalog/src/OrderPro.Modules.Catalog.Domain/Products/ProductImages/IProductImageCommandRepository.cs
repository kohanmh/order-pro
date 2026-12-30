namespace OrderPro.Modules.Catalog.Domain.Products.ProductImages;

public interface IProductImageCommandRepository : IGenericCommandRepository<ProductImage, Guid>
{
    void SetOriginalRowVersion(ProductImage image, byte[] rowVersion);
}
