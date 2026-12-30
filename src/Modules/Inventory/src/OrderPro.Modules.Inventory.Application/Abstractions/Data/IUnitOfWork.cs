using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.Modules.Inventory.Application.Abstractions.Data;

public interface IUnitOfWork : ICommandUnitOfWork
{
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
    Task<Result> ExecuteSerializableWithRecoveryAsync(Func<CancellationToken, Task<Result>> action,
        Func<Error, CancellationToken, Task<Result>> recover, Error concurrencyError, Error conflictError,
        CancellationToken cancellationToken = default);
}