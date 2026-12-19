using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.BuildingBlocks.Infrastructure.Data;

/// <summary>Persists all pending changes in the module's scoped DbContext.</summary>
public abstract class EfUnitOfWork<TDbContext>(TDbContext context) : ICommandUnitOfWork
    where TDbContext : DbContext
{
    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        context.SaveChangesAsync(cancellationToken);
}
