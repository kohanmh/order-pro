namespace OrderPro.Modules.Pricing.Domain.Vendors;

public interface IVendorCommandRepository : IGenericCommandRepository<Vendor, Guid>
{
    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default);
    Task<bool> IsActiveAsync(Guid id, CancellationToken cancellationToken = default);
    Task<bool> IsCodeTakenAsync(string code, Guid? excludeId, CancellationToken cancellationToken = default);
    void SetOriginalRowVersion(Vendor vendor, byte[] rowVersion);
}
