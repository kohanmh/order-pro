using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Infrastructure.Database;

internal sealed class EngagementUnitOfWork(EngagementDbContext context) : EfUnitOfWork<EngagementDbContext>(context), IUnitOfWork
{
    private readonly EngagementDbContext _context = context;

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
        catch (DbUpdateConcurrencyException)
        {
            return Result.Failure(concurrencyError);
        }
        catch (Exception exception) when (IsDeadlock(exception))
        {
            return Result.Failure(concurrencyError);
        }
        catch (DbUpdateException exception) when (conflictError == DiscountErrors.CodeAlreadyExists
            && exception.InnerException is SqlException { Number: 207 or 208 })
        {
            return Result.Failure(DiscountErrors.StorageSchemaOutOfDate);
        }
        catch (DbUpdateException)
        {
            return Result.Failure(conflictError);
        }
    }

    public async Task<bool> TryLockDiscountReservationsAsync(CancellationToken cancellationToken = default)
    {
        DiscountResourceLockResult result = await TryLockDiscountResourcesAsync(
            ["engagement-discount-reserve"],
            4000,
            cancellationToken);
        return result.Granted;
    }

    public async Task<DiscountResourceLockResult> TryLockDiscountResourcesAsync(
        IReadOnlyList<string> resources,
        int timeoutMilliseconds,
        CancellationToken cancellationToken = default)
    {
        if (resources.Count == 0)
        {
            return new DiscountResourceLockResult(true, 0, "GrantedImmediately", null, 0);
        }

        if (!_context.Database.IsRelational() || _context.Database.CurrentTransaction is null)
        {
            return new DiscountResourceLockResult(true, 0, "GrantedImmediately", null, 0);
        }

        long waited = 0;
        int lastCode = 0;
        string? lastType = null;
        foreach (string resourceName in resources)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            int code = await EfOwnedWriteTransaction.AcquireExclusiveApplicationLockAsync(
                _context,
                this,
                resourceName,
                timeoutMilliseconds,
                cancellationToken);
            watch.Stop();
            waited += watch.ElapsedMilliseconds;
            lastCode = code;
            lastType = ResourceType(resourceName);
            if (code < 0)
            {
                return new DiscountResourceLockResult(
                    false,
                    code,
                    InterpretLock(code),
                    lastType,
                    waited);
            }
        }

        return new DiscountResourceLockResult(
            true,
            lastCode,
            InterpretLock(lastCode),
            lastType,
            waited);
    }

    private static string ResourceType(string resource)
    {
        if (resource.StartsWith("engagement:reservation:", StringComparison.Ordinal))
        {
            return "reservation";
        }

        if (resource.StartsWith("engagement:discount:", StringComparison.Ordinal))
        {
            return "discount";
        }

        return "legacy";
    }

    private static string InterpretLock(int resultCode) =>
        resultCode switch
        {
            0 => "GrantedImmediately",
            1 => "GrantedAfterWait",
            -1 => "Timeout",
            -2 => "Cancelled",
            -3 => "DeadlockVictim",
            _ => "ParameterOrExecutionError"
        };

    public Task<IEngagementTransaction?> BeginTransactionAsync(CancellationToken cancellationToken = default) =>
        BeginAsync(TransactionIsolation.ReadCommitted, cancellationToken);

    public Task<IEngagementTransaction?> BeginSerializableTransactionAsync(CancellationToken cancellationToken = default) =>
        BeginAsync(TransactionIsolation.Serializable, cancellationToken);

    private async Task<IEngagementTransaction?> BeginAsync(TransactionIsolation isolation, CancellationToken cancellationToken)
    {
        EfOwnedWriteTransaction? transaction = await EfOwnedWriteTransaction.BeginAsync(_context, this, isolation, cancellationToken);
        return transaction is null ? null : new EngagementTransaction(transaction);
    }
    private static bool IsDeadlock(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is SqlException sql && sql.Number == 1205)
            {
                return true;
            }
        }

        return false;
    }

}

internal sealed class EngagementTransaction(EfOwnedWriteTransaction transaction) : IEngagementTransaction
{
    public Task CommitAsync(CancellationToken cancellationToken = default) =>
        transaction.CommitAsync(cancellationToken);

    public ValueTask DisposeAsync() => transaction.DisposeAsync();
}
