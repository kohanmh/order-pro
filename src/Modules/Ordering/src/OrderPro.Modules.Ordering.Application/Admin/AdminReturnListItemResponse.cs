

namespace OrderPro.Modules.Ordering.Application.Admin;

public sealed record AdminReturnListItemResponse(
    Guid Id,
    Guid OrderId,
    Guid CustomerId,
    string Status,
    DateTime CreatedAtUtc,
    int LineCount);
