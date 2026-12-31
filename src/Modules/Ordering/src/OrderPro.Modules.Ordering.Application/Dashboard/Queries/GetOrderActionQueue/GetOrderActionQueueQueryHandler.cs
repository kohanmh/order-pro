using OrderPro.Modules.Ordering.Application.Dashboard.Queries.Persistence;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Application.Dashboard.Queries.GetOrderActionQueue;

internal sealed class GetOrderActionQueueQueryHandler(
    IDashboardQueryRepository repository,
    IDateTimeProvider dateTimeProvider)
    : IQueryHandler<GetOrderActionQueueQuery, OrderActionQueueResponse>
{
    private static readonly int[] OpenStatuses =
    [
        (int)OrderStatus.Pending,
        (int)OrderStatus.Approved,
        (int)OrderStatus.Shipped
    ];

    public async Task<Result<OrderActionQueueResponse>> Handle(
        GetOrderActionQueueQuery request,
        CancellationToken cancellationToken)
    {
        int attentionLimit = request.AttentionLimit switch
        {
            < 1 => 5,
            > 20 => 20,
            _ => request.AttentionLimit
        };

        DateTime toUtc = request.ToUtc ?? dateTimeProvider.UtcNow;
        DateTime fromUtc = request.FromUtc ?? toUtc.AddDays(-7);
        if (fromUtc > toUtc)
        {
            (fromUtc, toUtc) = (toUtc, fromUtc);
        }

        IReadOnlyList<StatusCountRow> openRows = await repository.OpenCountsAsync(OpenStatuses, cancellationToken);

        var openByStatus = openRows.ToDictionary(x => x.Status);
        IReadOnlyList<OrderActionQueueStatusCount> openCounts =
        [
            CountFor(OrderStatus.Pending),
            CountFor(OrderStatus.Approved),
            CountFor(OrderStatus.Shipped)
        ];

        int cancelledInPeriod = await repository.CancelledCountAsync(fromUtc, toUtc, (int)OrderStatus.Cancelled, cancellationToken);

        IReadOnlyList<AttentionRow> attentionRows = await repository.AttentionAsync((int)OrderStatus.Pending, attentionLimit, cancellationToken);

        List<OrderActionQueueItemResponse> attention =
        [
            .. attentionRows.Select(row => new OrderActionQueueItemResponse(
                row.Id,
                row.Customer,
                row.Store,
                OrderStatusParser.ToWire(row.Status),
                row.TotalMinorUnits,
                row.Currency,
                row.CreatedAtUtc))
        ];

        return new OrderActionQueueResponse(
            fromUtc,
            toUtc,
            openCounts,
            cancelledInPeriod,
            attention);

        OrderActionQueueStatusCount CountFor(OrderStatus status)
        {
            int key = (int)status;
            return openByStatus.TryGetValue(key, out StatusCountRow? row)
                ? new OrderActionQueueStatusCount(OrderStatusParser.ToWire(status), row.Count, row.TotalMinorUnits)
                : new OrderActionQueueStatusCount(OrderStatusParser.ToWire(status), 0, 0);
        }
    }

    internal sealed record StatusCountRow(int Status, int Count, long TotalMinorUnits);

    internal sealed record AttentionRow(
        Guid Id,
        string Customer,
        string Store,
        int Status,
        long TotalMinorUnits,
        string Currency,
        DateTime CreatedAtUtc);
}
