using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Notification.Application.Abstractions.Data;

public interface IUnitOfWork : OrderPro.BuildingBlocks.Application.Data.ICommandUnitOfWork
{

    Task<Result> SaveAsync(Error conflictError, CancellationToken cancellationToken = default);
}
