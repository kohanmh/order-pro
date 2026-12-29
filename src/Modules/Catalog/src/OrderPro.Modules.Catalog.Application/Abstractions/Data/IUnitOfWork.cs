using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Application.Abstractions.Data;

public interface IUnitOfWork : ICommandUnitOfWork
{
    Task<Result> SaveAsync(Error concurrencyError, Error conflictError, CancellationToken cancellationToken = default);


    /// <summary>Stages one atomic write and commits it using the module transaction executor.</summary>
    Task<Result> SaveInTransactionAsync(
        Action stageChanges,
        Error concurrencyError,
        Error conflictError,
        CancellationToken cancellationToken);

    /// <summary>
    /// Drops tracked entities after a failed SaveAsync so bulk import can continue with the next chunk.
    /// </summary>
    void ClearChanges();
}
