namespace OrderPro.Modules.Catalog.Domain.ReadModels.VendorProducts;

public interface IVendorProductReadModelRepository
{
    Task<VendorProductReadModel?> GetAsync(Guid vendorProductId, CancellationToken cancellationToken = default);

    void Insert(VendorProductReadModel vendorProductReadModel);
}
