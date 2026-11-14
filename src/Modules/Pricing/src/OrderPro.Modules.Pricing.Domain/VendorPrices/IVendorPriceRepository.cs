namespace OrderPro.Modules.Pricing.Domain.VendorPrices;

public interface IVendorPriceRepository
{
    Task<VendorPrice?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<VendorPrice>> GetByIdsForUpdateAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default);

    void Insert(VendorPrice vendorPrice);
    void SetOriginalRowVersion(VendorPrice vendorPrice, byte[] rowVersion);
}
