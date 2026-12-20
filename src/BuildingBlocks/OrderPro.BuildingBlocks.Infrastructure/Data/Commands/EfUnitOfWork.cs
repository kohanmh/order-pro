using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.BuildingBlocks.Infrastructure.Data;

/// <summary>Persists all pending changes in the module's scoped DbContext.</summary>
public abstract class EfUnitOfWork<TDbContext>(TDbContext context) : ICommandUnitOfWork
    where TDbContext : DbContext
{
    protected internal TDbContext Context { get; } = context;

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await Context.SaveChangesAsync(cancellationToken);
        }
        catch (Exception exception) when (PersistenceExceptionClassifier.IdentifyCommandWriteFailure(exception) is { } failure)
        {
            throw failure;
        }
    }
}
