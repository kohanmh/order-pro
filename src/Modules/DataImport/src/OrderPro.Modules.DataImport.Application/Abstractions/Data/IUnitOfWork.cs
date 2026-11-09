using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.DataImport.Application.Abstractions.Data;

public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
    Task<Result> SaveAsync(Error concurrencyError, Error conflictError, CancellationToken cancellationToken = default);
}
