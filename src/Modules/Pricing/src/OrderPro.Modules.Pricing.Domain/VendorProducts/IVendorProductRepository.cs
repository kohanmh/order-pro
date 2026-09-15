namespace OrderPro.Modules.Pricing.Domain.VendorProducts;

public interface IVendorProductRepository
{
    Task<VendorProduct?> GetAsync(Guid id, CancellationToken cancellationToken = default);
    void Insert(VendorProduct vendorProduct);
    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default);
    Task<bool> IsActiveAsync(Guid id, CancellationToken cancellationToken = default);
    Task<bool> ExistsForBranchAndProductAsync(
        Guid vendorBranchId,
        Guid productId,
        Guid? excludeId,
        CancellationToken cancellationToken = default);
    void SetOriginalRowVersion(VendorProduct vendorProduct, byte[] rowVersion);
}
