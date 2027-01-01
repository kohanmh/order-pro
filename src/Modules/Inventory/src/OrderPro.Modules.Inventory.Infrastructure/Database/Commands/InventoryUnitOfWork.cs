using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;

namespace OrderPro.Modules.Inventory.Infrastructure.Database.Commands;

internal sealed class InventoryUnitOfWork(InventoryDbContext context, IServiceProvider services) : EfUnitOfWork<InventoryDbContext>(context), IUnitOfWork
{
    private readonly InventoryDbContext db = context;
    public async Task<Result> SaveAsync(Error concurrencyError, Error conflictError, CancellationToken cancellationToken = default)
    {
        try
        {
            await SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (CommandWriteException exception)
        {
            return Result.Failure(exception.IsConcurrency ? concurrencyError : conflictError);
        }
        catch (DbUpdateException)
        {
            return Result.Failure(conflictError);
        }
    }

    public async Task<Result<T>> ExecuteSerializableAsync<T>(Func<CancellationToken, Task<Result<T>>> action,
        Error concurrencyError, Error conflictError, CancellationToken cancellationToken = default)
    {
        Result<T>? value = null;
        Result result = await ExecuteSerializableAsync(async ct =>
        {
            value = await action(ct);
            return value.IsFailure ? Result.Failure(value.Error) : Result.Success();
        }, concurrencyError, conflictError, cancellationToken);
        return result.IsFailure ? Result.Failure<T>(result.Error) : value!;
    }

    public async Task<Result> ExecuteSerializableAsync(Func<CancellationToken, Task<Result>> action,
        Error concurrencyError, Error conflictError, CancellationToken cancellationToken = default)
    {
        try
        {
            return await services.GetRequiredService<ITransactionExecutor<IUnitOfWork>>()
                .ExecuteAsync(this, action, TransactionIsolation.Serializable, cancellationToken);
        }
        catch (CommandWriteException exception)
        {
            return Result.Failure(exception.IsConcurrency ? concurrencyError : conflictError);
        }
        catch (Exception exception) when (PersistenceExceptionClassifier.Classify(exception).ProviderErrorNumber is 1205 or 1222)
        {
            // The owned transaction has rolled back; report the concurrency conflict, never oversell.
            return Result.Failure(concurrencyError);
        }
        catch (DbUpdateException)
        {
            return Result.Failure(conflictError);
        }
    }

    public Task<Result> ExecuteSerializableWithRecoveryAsync(Func<CancellationToken, Task<Result>> action,
        Func<Error, CancellationToken, Task<Result>> recover, Error concurrencyError, Error conflictError,
        CancellationToken cancellationToken = default) => ExecuteSerializableAsync(async ct =>
    {
        Result result = await action(ct);
        if (result.IsSuccess || result.Error.Type is not ErrorType.Problem and not ErrorType.NotFound)
        {
            return result;
        }
        // Both delegates stage only; discard the unsuccessful reservation before staging its failure outcome.
        foreach (EntityEntry<IAggregateRoot> entry in db.ChangeTracker.Entries<IAggregateRoot>())
        {
            entry.Entity.ClearDomainEvents();
        }
        db.ChangeTracker.Clear();
        return await recover(result.Error, ct);
    }, concurrencyError, conflictError, cancellationToken);
}
