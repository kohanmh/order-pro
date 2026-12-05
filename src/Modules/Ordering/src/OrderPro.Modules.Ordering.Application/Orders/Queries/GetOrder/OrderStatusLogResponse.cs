namespace OrderPro.Modules.Ordering.Application.Orders.Queries.GetOrder;

public sealed record OrderStatusLogResponse(
    string FromStatus,
    string ToStatus,
    DateTime OccurredAtUtc);
