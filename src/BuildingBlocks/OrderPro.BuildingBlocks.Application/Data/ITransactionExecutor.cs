using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.BuildingBlocks.Application.Data;

/// <summary>Runs a single write operation in the owning module's scoped context.</summary>
/// <remarks>The callback stages changes. The supplied unit of work saves once before the executor commits on success.</remarks>
public interface ITransactionExecutor<in TUnitOfWork> where TUnitOfWork : ICommandUnitOfWork
{
    Task<Result> ExecuteAsync(
        TUnitOfWork unitOfWork,
        Func<CancellationToken, Task<Result>> action,
        TransactionIsolation isolation,
        CancellationToken cancellationToken = default);

    /// <summary>Optionally runs one new transaction after the database rolls back a deadlock victim.</summary>
    /// <remarks>Enable retry only when the callback can be replayed without external side effects.</remarks>
    Task<Result> ExecuteAsync(
        TUnitOfWork unitOfWork,
        Func<CancellationToken, Task<Result>> action,
        TransactionIsolation isolation,
        bool retryOnDeadlock,
        CancellationToken cancellationToken);
}
