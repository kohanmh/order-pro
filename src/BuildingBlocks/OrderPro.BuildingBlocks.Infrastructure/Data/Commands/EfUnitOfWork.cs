using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.BuildingBlocks.Infrastructure.Data;

/// <summary>Persists all pending changes in the module's scoped DbContext.</summary>
public abstract class EfUnitOfWork<TDbContext>(TDbContext context) : ICommandUnitOfWork
    where TDbContext : DbContext
{
    internal bool Owns(TDbContext candidate) => ReferenceEquals(context, candidate);

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            if (context is ModuleDbContext module)
            {
                await module.SaveFromUnitOfWorkAsync(cancellationToken);
            }
            else
            {
                await context.SaveChangesAsync(cancellationToken);
            }
        }
        catch (Exception exception) when (PersistenceExceptionClassifier.IdentifyCommandWriteFailure(exception) is { } failure)
        {
            throw failure;
        }
    }
}
