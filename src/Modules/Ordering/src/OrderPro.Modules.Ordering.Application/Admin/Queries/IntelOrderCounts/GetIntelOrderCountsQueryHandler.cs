using OrderPro.Modules.Ordering.Application.Admin.Queries.Persistence;
using OrderPro.Modules.Ordering.Domain.Orders;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.IntelOrderCounts;

internal sealed class GetIntelOrderCountsQueryHandler(
    IAdminQueryRepository repository,
    IDateTimeProvider clock)
    : IQueryHandler<GetIntelOrderCountsQuery, IReadOnlyList<IntelOrderCountResponse>>
{
    public async Task<Result<IReadOnlyList<IntelOrderCountResponse>>> Handle(
        GetIntelOrderCountsQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Guid[] ids = request.CustomerIds
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToArray();
        if (ids.Length == 0)
        {
            return Array.Empty<IntelOrderCountResponse>();
        }

        int days = request.Days < 1 ? 1 : Math.Min(request.Days, 3650);
        DateTime since = clock.UtcNow.AddDays(-days);

        int[] excludedStatuses = [(int)OrderStatus.Cancelled, (int)OrderStatus.Rejected];
        return Result.Success(await repository.GetIntelOrderCountsAsync(since, ids, excludedStatuses, cancellationToken));
    }
}
