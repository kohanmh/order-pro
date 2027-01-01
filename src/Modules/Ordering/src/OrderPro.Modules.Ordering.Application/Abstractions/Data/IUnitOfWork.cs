using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Application.Abstractions.Data;

public interface IUnitOfWork : ICommandUnitOfWork
{

    IModuleWriteTransaction CaptureAtomicTransaction() => throw new NotSupportedException();
    Task<Result> ExecuteSingleFlushSerializableAsync(Func<CancellationToken, Task<Result>> action,
        Error concurrencyError, Error conflictError, CancellationToken cancellationToken = default) =>
        ExecuteSerializableAsync(action, concurrencyError, conflictError, cancellationToken);

    // Release only committed tracking between independently committed bulk items.
    void ReleaseCommittedTracking();

    Task<Result> SaveAsync(
        Error concurrencyError,
        Error conflictError,
        CancellationToken cancellationToken = default);

    Task<Result<T>> ExecuteSerializableAsync<T>(
        Func<CancellationToken, Task<Result<T>>> action,
        Error concurrencyError,
        Error conflictError,
        CancellationToken cancellationToken = default);

    Task<Result> ExecuteSerializableAsync(
        Func<CancellationToken, Task<Result>> action,
        Error concurrencyError,
        Error conflictError,
        CancellationToken cancellationToken = default);
}
