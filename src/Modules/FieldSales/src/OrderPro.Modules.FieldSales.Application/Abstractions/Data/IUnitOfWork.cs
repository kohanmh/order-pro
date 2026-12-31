using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.Application.Abstractions.Data;

public interface IUnitOfWork : ICommandUnitOfWork
{

    Task<Result> SaveAsync(
        Error concurrencyError,
        Error conflictError,
        CancellationToken cancellationToken = default);
}
