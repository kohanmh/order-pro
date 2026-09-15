namespace OrderPro.Modules.Pricing.Domain.Vendors;

public interface IVendorRepository
{
    Task<Vendor?> GetAsync(Guid id, CancellationToken cancellationToken = default);
    void Insert(Vendor vendor);
    void Delete(Vendor vendor);
    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default);
    Task<bool> IsActiveAsync(Guid id, CancellationToken cancellationToken = default);
    Task<bool> IsCodeTakenAsync(string code, Guid? excludeId, CancellationToken cancellationToken = default);
    void SetOriginalRowVersion(Vendor vendor, byte[] rowVersion);
}
