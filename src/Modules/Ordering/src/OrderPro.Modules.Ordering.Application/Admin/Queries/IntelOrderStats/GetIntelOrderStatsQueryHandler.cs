using OrderPro.Modules.Ordering.Application.Admin.Queries.Persistence;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.IntelOrderStats;

internal sealed class GetIntelOrderStatsQueryHandler(
    IAdminQueryRepository repository,
    IDateTimeProvider clock)
    : IQueryHandler<GetIntelOrderStatsQuery, IReadOnlyList<IntelOrderStatResponse>>
{
    public async Task<Result<IReadOnlyList<IntelOrderStatResponse>>> Handle(
        GetIntelOrderStatsQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        int days = request.Days < 1 ? 365 : Math.Min(request.Days, 3650);
        DateTime since = clock.UtcNow.AddDays(-days);

        int[] excludedStatuses = [(int)OrderStatus.Cancelled, (int)OrderStatus.Rejected];
        return Result.Success(await repository.GetIntelOrderStatsAsync(since, excludedStatuses, cancellationToken));
    }
}
