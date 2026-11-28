

namespace OrderPro.Modules.Ordering.Application.Dashboard.Queries.GetOrderActionQueue;

public sealed record OrderActionQueueResponse(
    DateTime FromUtc,
    DateTime ToUtc,
    IReadOnlyList<OrderActionQueueStatusCount> OpenCounts,
    int CancelledInPeriod,
    IReadOnlyList<OrderActionQueueItemResponse> Attention);

public sealed record OrderActionQueueStatusCount(
    string Status,
    int Count,
    long TotalMinorUnits);

public sealed record OrderActionQueueItemResponse(
    Guid Id,
    string Customer,
    string Store,
    string Status,
    long TotalMinorUnits,
    string Currency,
    DateTime CreatedAtUtc);
