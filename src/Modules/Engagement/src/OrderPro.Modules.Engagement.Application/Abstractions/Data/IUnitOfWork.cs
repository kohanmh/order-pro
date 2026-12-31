using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.Application.Abstractions.Data;

public interface IUnitOfWork : ICommandUnitOfWork
{

    Task<Result> SaveAsync(
        Error concurrencyError,
        Error conflictError,
        CancellationToken cancellationToken = default);

    Task<IEngagementTransaction?> BeginTransactionAsync(CancellationToken cancellationToken = default);

    Task<IEngagementTransaction?> BeginSerializableTransactionAsync(
        CancellationToken cancellationToken = default);

    Task<bool> TryLockDiscountReservationsAsync(CancellationToken cancellationToken = default);

    Task<DiscountResourceLockResult> TryLockDiscountResourcesAsync(
        IReadOnlyList<string> resources,
        int timeoutMilliseconds,
        CancellationToken cancellationToken = default);
}

public interface IEngagementTransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken cancellationToken = default);
}
