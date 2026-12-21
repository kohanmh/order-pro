using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Data;

namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Inbox;

internal sealed class ModuleInboxTransactionExecutor<TDbContext, TUnitOfWork>(TDbContext context, TUnitOfWork scopedUnitOfWork)
    : ITransactionExecutor<TUnitOfWork>
    where TDbContext : DbContext
    where TUnitOfWork : class, ICommandUnitOfWork
{
    private readonly EfTransactionExecutor<TUnitOfWork, TDbContext> ownedExecutor = new(context);
    private Guid? consumerTransactionId;
    private bool failed;
    private bool executing;

    internal void Bind(Guid transactionId)
    {
        if (consumerTransactionId is not null || !MatchesSerializableTransaction(transactionId))
        {
            throw new InvalidOperationException("The module consumer does not own this Serializable transaction.");
        }

        consumerTransactionId = transactionId;
    }

    internal void EnsureCanCommit()
    {
        if (failed)
        {
            throw new InvalidOperationException("The inbox transaction contains a failed command.");
        }
    }

    internal void DiscardChanges()
    {
        foreach (EntityEntry<IAggregateRoot> entry in context.ChangeTracker.Entries<IAggregateRoot>())
        {
            entry.Entity.ClearDomainEvents();
        }

        context.ChangeTracker.Clear();
    }

    internal void Release()
    {
        consumerTransactionId = null;
        failed = false;
    }

    public Task<Result> ExecuteAsync(
        TUnitOfWork unitOfWork, Func<CancellationToken, Task<Result>> action,
        TransactionIsolation isolation, CancellationToken cancellationToken = default) =>
        ExecuteAsync(unitOfWork, action, isolation, retryOnDeadlock: false, cancellationToken);

    public async Task<Result> ExecuteAsync(
        TUnitOfWork unitOfWork, Func<CancellationToken, Task<Result>> action,
        TransactionIsolation isolation, bool retryOnDeadlock, CancellationToken cancellationToken)
    {
        if (consumerTransactionId is not Guid transactionId)
        {
            return await ownedExecutor.ExecuteAsync(unitOfWork, action, isolation, retryOnDeadlock, cancellationToken);
        }

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            EnsureCanCommit();
            if (executing || !ReferenceEquals(scopedUnitOfWork, unitOfWork) || isolation != TransactionIsolation.Serializable
                || !MatchesSerializableTransaction(transactionId) || context.ChangeTracker.HasChanges()
                || context.ChangeTracker.Entries<IAggregateRoot>().Any(entry => entry.Entity.DomainEvents().Count != 0))
            {
                throw new InvalidOperationException("The module command requires a clean context and its own unit of work in the bound Serializable consumer transaction.");
            }

            Result result;
            executing = true;
            context.SavingChanges += RejectEarlySave;
            try
            {
                result = await action(cancellationToken);
            }
            finally
            {
                context.SavingChanges -= RejectEarlySave;
                executing = false;
            }

            if (result.IsFailure)
            {
                failed = true;
                DiscardChanges();
                return result;
            }

            EnsureCanCommit();
            cancellationToken.ThrowIfCancellationRequested();
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return result;
        }
        catch
        {
            failed = true;
            DiscardChanges();
            throw;
        }
    }

    private bool MatchesSerializableTransaction(Guid transactionId) =>
        context.Database.CurrentTransaction is { } current
        && current.TransactionId == transactionId
        && current.GetDbTransaction().IsolationLevel == IsolationLevel.Serializable;

    private static void RejectEarlySave(object? sender, SavingChangesEventArgs args) =>
        throw new InvalidOperationException("The command callback must stage changes. The executor owns SaveChanges.");
}
