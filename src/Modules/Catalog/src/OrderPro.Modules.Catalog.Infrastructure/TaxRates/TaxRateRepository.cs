using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Catalog.Domain.TaxRates;
using OrderPro.Modules.Catalog.Infrastructure.Database;

namespace OrderPro.Modules.Catalog.Infrastructure.TaxRates;

internal sealed class TaxRateRepository(CommandRepositoryContext<CatalogDbContext> session)
    : GenericCommandRepository<TaxRate, Guid, CatalogDbContext>(session), ITaxRateRepository
{
    public Task<TaxRate?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        GetByIdAsync(id, cancellationToken);

    public void Insert(TaxRate taxRate) => Add(taxRate);

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
        ExistsAsync(x => x.Id == id, cancellationToken);

    public Task<bool> IsNameTakenAsync(string name, Guid? excludeId, CancellationToken cancellationToken = default) =>
        ExistsAsync(
            x => x.Name == name && (excludeId == null || x.Id != excludeId),
            cancellationToken);

    public Task<bool> HasActiveDefaultAsync(Guid? excludeId, CancellationToken cancellationToken = default) =>
        ExistsAsync(
            x => x.IsActive && x.IsDefault && (excludeId == null || x.Id != excludeId),
            cancellationToken);

    public void SetOriginalRowVersion(TaxRate taxRate, byte[] rowVersion) =>
        SetOriginalValue(taxRate, x => x.RowVersion, rowVersion);
}
