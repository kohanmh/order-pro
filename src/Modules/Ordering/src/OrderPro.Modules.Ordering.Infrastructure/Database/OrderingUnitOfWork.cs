using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;

namespace OrderPro.Modules.Ordering.Infrastructure.Database;

internal sealed class OrderingUnitOfWork(OrderingDbContext context, IServiceProvider? services = null) : EfUnitOfWork<OrderingDbContext>(context), IUnitOfWork
{
    private readonly OrderingDbContext _context = context;

    public IModuleWriteTransaction CaptureAtomicTransaction() => ModuleWriteTransaction.Capture(_context);
    public async Task<Result> ExecuteSingleFlushSerializableAsync(Func<CancellationToken, Task<Result>> action,
        Error concurrencyError, Error conflictError, CancellationToken cancellationToken = default)
    {
        if (services is null)
        {
            return await ExecuteSerializableAsync(action, concurrencyError, conflictError, cancellationToken);
        }
        try
        {
            return await services.GetRequiredService<ITransactionExecutor<IUnitOfWork>>()
                .ExecuteAsync(this, action, TransactionIsolation.Serializable, cancellationToken);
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

    public void ReleaseCommittedTracking()
    {
        if (_context.Database.CurrentTransaction is not null || _context.ChangeTracker.HasChanges())
        {
            throw new InvalidOperationException("Only committed tracking can be released between independently committed Ordering operations.");
        }
        _context.ChangeTracker.Clear();
    }

    public async Task<Result> SaveAsync(
        Error concurrencyError,
        Error conflictError,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (CommandWriteException exception) when (exception.IsConcurrency)
        {
            return Result.Failure(concurrencyError);
        }
        catch (CommandWriteException)
        {
            return Result.Failure(conflictError);
        }
        catch (DbUpdateException)
        {
            return Result.Failure(conflictError);
        }
    }

    public Task<Result<T>> ExecuteSerializableAsync<T>(
        Func<CancellationToken, Task<Result<T>>> action,
        Error concurrencyError,
        Error conflictError,
        CancellationToken cancellationToken = default) =>
        ExecuteAsync(action, concurrencyError, conflictError, cancellationToken);

    public async Task<Result> ExecuteSerializableAsync(
        Func<CancellationToken, Task<Result>> action,
        Error concurrencyError,
        Error conflictError,
        CancellationToken cancellationToken = default)
    {
        Result<bool> result = await ExecuteAsync(
            async ct =>
            {
                Result inner = await action(ct);
                return inner.IsFailure ? Result.Failure<bool>(inner.Error) : Result.Success(true);
            },
            concurrencyError,
            conflictError,
            cancellationToken);

        return result.IsFailure ? Result.Failure(result.Error) : Result.Success();
    }

    private async Task<Result<T>> ExecuteAsync<T>(
        Func<CancellationToken, Task<Result<T>>> action,
        Error concurrencyError,
        Error conflictError,
        CancellationToken cancellationToken)
    {
        await using EfOwnedWriteTransaction transaction =
            await EfOwnedWriteTransaction.BeginAsync(_context, this, TransactionIsolation.Serializable, cancellationToken)
            ?? throw new InvalidOperationException("Ordering requires a relational transaction.");

        bool committed = false;
        try
        {
            Result<T> result = await action(cancellationToken);
            if (result.IsFailure)
            {
                return result;
            }

            await SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            committed = true;
            return result;
        }
        catch (CommandWriteException exception) when (exception.IsConcurrency)
        {
            return Result.Failure<T>(concurrencyError);
        }
        catch (CommandWriteException)
        {
            return Result.Failure<T>(conflictError);
        }
        catch (DbUpdateException)
        {
            return Result.Failure<T>(conflictError);
        }
        catch (Microsoft.Data.SqlClient.SqlException)
        {
            // Serializable deadlocks / lock timeouts must not become unhandled HTTP 500.
            return Result.Failure<T>(concurrencyError);
        }
        finally
        {
            if (!committed)
            {
                _context.ChangeTracker.Clear();
            }
        }
    }

}
