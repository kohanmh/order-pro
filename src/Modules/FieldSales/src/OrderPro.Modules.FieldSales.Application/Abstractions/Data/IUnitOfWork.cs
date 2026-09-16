using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.Application.Abstractions.Data;

public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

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
