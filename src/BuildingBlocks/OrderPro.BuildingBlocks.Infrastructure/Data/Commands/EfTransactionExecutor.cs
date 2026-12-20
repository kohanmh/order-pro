using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.BuildingBlocks.Infrastructure.Data;

public sealed class EfTransactionExecutor<TUnitOfWork, TDbContext>(TDbContext context) : ITransactionExecutor<TUnitOfWork>
    where TUnitOfWork : ICommandUnitOfWork
    where TDbContext : DbContext
{
    public Task<Result> ExecuteAsync(
        TUnitOfWork unitOfWork,
        Func<CancellationToken, Task<Result>> action,
        TransactionIsolation isolation,
        CancellationToken cancellationToken = default) =>
        ExecuteOnceAsync(unitOfWork, action, isolation, cancellationToken);

    public async Task<Result> ExecuteAsync(
        TUnitOfWork unitOfWork,
        Func<CancellationToken, Task<Result>> action,
        TransactionIsolation isolation,
        bool retryOnDeadlock,
        CancellationToken cancellationToken)
    {
        try
        {
            return await ExecuteOnceAsync(unitOfWork, action, isolation, cancellationToken);
        }
        catch (Exception exception) when (retryOnDeadlock && PersistenceExceptionClassifier.IsDeadlockVictim(exception))
        {
            return await ExecuteOnceAsync(unitOfWork, action, isolation, cancellationToken);
        }
    }

    private async Task<Result> ExecuteOnceAsync(
        TUnitOfWork unitOfWork,
        Func<CancellationToken, Task<Result>> action,
        TransactionIsolation isolation,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (unitOfWork is not EfUnitOfWork<TDbContext> scoped || !ReferenceEquals(scoped.Context, context))
        {
            throw new InvalidOperationException("The unit of work must belong to this transaction scope.");
        }

        if (context.Database.CurrentTransaction is not null || System.Transactions.Transaction.Current is not null)
        {
            throw new InvalidOperationException("The transaction executor cannot run inside another transaction.");
        }

        if (context.Database.CreateExecutionStrategy().RetriesOnFailure)
        {
            throw new InvalidOperationException("This transaction does not support replay with a retrying execution strategy.");
        }

        if (context.ChangeTracker.HasChanges()
            || context.ChangeTracker.Entries<IAggregateRoot>().Any(entry => entry.Entity.DomainEvents().Count != 0))
        {
            throw new InvalidOperationException("The transaction executor requires a context without pending changes.");
        }

        bool committed = false;
        try
        {
            await using IDbContextTransaction transaction =
                await context.Database.BeginTransactionAsync(ToIsolationLevel(isolation), cancellationToken);

            Result result;
            context.SavingChanges += RejectEarlySave;
            try
            {
                result = await action(cancellationToken);
            }
            finally
            {
                context.SavingChanges -= RejectEarlySave;
            }

            if (result.IsFailure)
            {
                return result;
            }

            await unitOfWork.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            committed = true;
            return result;
        }
        catch (Exception exception) when (exception is not CommandWriteException && PersistenceExceptionClassifier.IdentifyCommandWriteFailure(exception) is { } failure)
        {
            throw failure;
        }
        finally
        {
            if (!committed)
            {
                // The entry guard established that this operation owns all staged changes.
                // Clearing the tracker does not assert that a failed commit was rolled back.
                context.ChangeTracker.Clear();
            }
        }
    }

    private static void RejectEarlySave(object? sender, SavingChangesEventArgs args) =>
        throw new InvalidOperationException("The transaction executor owns SaveChanges. Stage changes in the callback.");

    private static IsolationLevel ToIsolationLevel(TransactionIsolation isolation) => isolation switch
    {
        TransactionIsolation.ReadCommitted => IsolationLevel.ReadCommitted,
        TransactionIsolation.RepeatableRead => IsolationLevel.RepeatableRead,
        TransactionIsolation.Serializable => IsolationLevel.Serializable,
        TransactionIsolation.Snapshot => IsolationLevel.Snapshot,
        _ => throw new ArgumentOutOfRangeException(nameof(isolation))
    };
}
