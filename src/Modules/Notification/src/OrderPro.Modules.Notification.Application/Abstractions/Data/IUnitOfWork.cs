using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Notification.Application.Abstractions.Data;

public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    Task<Result> SaveAsync(Error conflictError, CancellationToken cancellationToken = default);
}
