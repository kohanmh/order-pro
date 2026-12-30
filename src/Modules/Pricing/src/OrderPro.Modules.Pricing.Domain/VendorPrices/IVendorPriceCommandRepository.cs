namespace OrderPro.Modules.Pricing.Domain.VendorPrices;

public interface IVendorPriceCommandRepository : IGenericCommandRepository<VendorPrice, Guid>
{

    Task<IReadOnlyList<VendorPrice>> GetByIdsForUpdateAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default);

    void SetOriginalRowVersion(VendorPrice vendorPrice, byte[] rowVersion);
}
