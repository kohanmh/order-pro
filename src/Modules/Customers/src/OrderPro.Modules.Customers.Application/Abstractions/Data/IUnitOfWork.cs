using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Abstractions.Data;

public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
    Task<Result> SaveAsync(Error concurrencyError, Error conflictError, CancellationToken cancellationToken = default);

    /// <summary>
    /// Drops tracked entities after a failed SaveAsync so bulk import can continue with the next chunk.
    /// </summary>
    void ClearChanges();
}
