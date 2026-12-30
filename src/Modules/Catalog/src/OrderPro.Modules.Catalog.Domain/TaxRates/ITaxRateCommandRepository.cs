namespace OrderPro.Modules.Catalog.Domain.TaxRates;

public interface ITaxRateCommandRepository : IGenericCommandRepository<TaxRate, Guid>
{
    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default);
    Task<bool> IsNameTakenAsync(string name, Guid? excludeId, CancellationToken cancellationToken = default);
    Task<bool> HasActiveDefaultAsync(Guid? excludeId, CancellationToken cancellationToken = default);
    void SetOriginalRowVersion(TaxRate taxRate, byte[] rowVersion);
}
