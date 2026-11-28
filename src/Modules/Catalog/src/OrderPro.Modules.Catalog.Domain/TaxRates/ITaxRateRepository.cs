using OrderPro.Modules.Catalog.Domain.Products;
namespace OrderPro.Modules.Catalog.Domain.TaxRates;

public interface ITaxRateRepository
{
    Task<TaxRate?> GetAsync(Guid id, CancellationToken cancellationToken = default);
    void Insert(TaxRate taxRate);
    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default);
    Task<bool> IsNameTakenAsync(string name, Guid? excludeId, CancellationToken cancellationToken = default);
    Task<bool> HasActiveDefaultAsync(Guid? excludeId, CancellationToken cancellationToken = default);
    void SetOriginalRowVersion(TaxRate taxRate, byte[] rowVersion);
}
