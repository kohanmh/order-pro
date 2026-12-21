using System.Data;
using Microsoft.EntityFrameworkCore;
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

    internal void Bind(Guid transactionId)
    {
        if (consumerTransactionId is not null || !MatchesSerializableTransaction(transactionId))
        {
            throw new InvalidOperationException("The module consumer does not own this Serializable transaction.");
        }

        consumerTransactionId = transactionId;
    }

    internal void Release() => consumerTransactionId = null;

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

        cancellationToken.ThrowIfCancellationRequested();
        if (!ReferenceEquals(scopedUnitOfWork, unitOfWork) || isolation != TransactionIsolation.Serializable
            || !MatchesSerializableTransaction(transactionId) || context.ChangeTracker.HasChanges())
        {
            throw new InvalidOperationException("The module command requires its own scoped unit of work in the bound Serializable consumer transaction.");
        }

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

        if (result.IsSuccess)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return result;
    }

    private bool MatchesSerializableTransaction(Guid transactionId) =>
        context.Database.CurrentTransaction is { } current
        && current.TransactionId == transactionId
        && current.GetDbTransaction().IsolationLevel == IsolationLevel.Serializable;

    private static void RejectEarlySave(object? sender, SavingChangesEventArgs args) =>
        throw new InvalidOperationException("The command callback must stage changes. The executor owns SaveChanges.");
}
