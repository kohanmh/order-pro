using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Domain.TaxRates;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Catalog.Infrastructure.Database;

namespace OrderPro.Modules.Catalog.Infrastructure.TaxRates;

internal sealed class TaxRateRepository(CatalogDbContext context) : ITaxRateRepository
{
    public async Task<TaxRate?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.TaxRates.FindAsync([id], cancellationToken);

    public void Insert(TaxRate taxRate) => context.TaxRates.Add(taxRate);

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.TaxRates.AnyAsync(x => x.Id == id, cancellationToken);

    public Task<bool> IsNameTakenAsync(string name, Guid? excludeId, CancellationToken cancellationToken = default) =>
        context.TaxRates.AnyAsync(
            x => x.Name == name && (excludeId == null || x.Id != excludeId),
            cancellationToken);

    public Task<bool> HasActiveDefaultAsync(Guid? excludeId, CancellationToken cancellationToken = default) =>
        context.TaxRates.AnyAsync(
            x => x.IsActive && x.IsDefault && (excludeId == null || x.Id != excludeId),
            cancellationToken);

    public void SetOriginalRowVersion(TaxRate taxRate, byte[] rowVersion) =>
        context.Entry(taxRate).Property(x => x.RowVersion).OriginalValue = rowVersion;
}
