using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Ordering.Application.Dashboard.Queries.GetOrderActionQueue;

public sealed record GetOrderActionQueueQuery(
    DateTime? FromUtc,
    DateTime? ToUtc,
    int AttentionLimit) : IQuery<OrderActionQueueResponse>;
