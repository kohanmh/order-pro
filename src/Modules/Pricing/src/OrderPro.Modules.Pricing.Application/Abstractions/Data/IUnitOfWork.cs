using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.Modules.Pricing.Application.Abstractions.Data;

public interface IUnitOfWork : ICommandUnitOfWork
{
    Task<Result> SaveAsync(Error concurrencyError, Error conflictError, CancellationToken cancellationToken = default);
    Task<Result> ExecuteInTransactionAsync(Func<CancellationToken, Task<Result>> stage, Error concurrencyError,
        Error conflictError, CancellationToken cancellationToken);
}
