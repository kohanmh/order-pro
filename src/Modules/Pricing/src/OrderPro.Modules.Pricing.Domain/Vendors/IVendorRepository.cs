namespace OrderPro.Modules.Pricing.Domain.Vendors;

public interface IVendorRepository
{
    Task<Vendor?> GetAsync(Guid id, CancellationToken cancellationToken = default);
    void Insert(Vendor vendor);
    void Delete(Vendor vendor);
}