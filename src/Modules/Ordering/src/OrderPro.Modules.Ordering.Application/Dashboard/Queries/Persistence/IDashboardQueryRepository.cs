using OrderPro.Modules.Ordering.Application.Dashboard.Queries.GetOrderActionQueue;

namespace OrderPro.Modules.Ordering.Application.Dashboard.Queries.Persistence;

internal interface IDashboardQueryRepository : IQueryRepository
{
    Task<IReadOnlyList<GetOrderActionQueueQueryHandler.StatusCountRow>> OpenCountsAsync(int[] openStatuses, CancellationToken cancellationToken);
    Task<int> CancelledCountAsync(DateTime fromUtc, DateTime toUtc, int cancelled, CancellationToken cancellationToken);
    Task<IReadOnlyList<GetOrderActionQueueQueryHandler.AttentionRow>> AttentionAsync(int pending, int take, CancellationToken cancellationToken);
}
