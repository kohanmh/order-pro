using OrderPro.Modules.Ordering.Domain.ProductSubstitutions;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Modules.Ordering.Infrastructure.Shipments;

internal sealed class ProductSubstitutionRepository(OrderingDbContext context) : IProductSubstitutionRepository
{
    public Task<ProductSubstitution?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.ProductSubstitutions.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<IReadOnlyList<ProductSubstitution>> ListAsync(CancellationToken cancellationToken = default) =>
        await context.ProductSubstitutions.AsNoTracking().Take(250).ToListAsync(cancellationToken);

    public void Insert(ProductSubstitution substitution) => context.ProductSubstitutions.Add(substitution);
}
