using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.DataImport.Application.Abstractions.Data;

public interface IUnitOfWork : ICommandUnitOfWork
{
    // Extract owns each committed page independently; release only committed EF tracking.
    void ReleaseCommittedTracking();

    Task<Result> SaveAsync(Error concurrencyError, Error conflictError, CancellationToken cancellationToken = default);
}
