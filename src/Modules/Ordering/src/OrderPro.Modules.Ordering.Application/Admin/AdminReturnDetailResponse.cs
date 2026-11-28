

namespace OrderPro.Modules.Ordering.Application.Admin;

public sealed record AdminReturnDetailResponse(
    Guid Id,
    Guid OrderId,
    Guid CustomerId,
    string Status,
    DateTime CreatedAtUtc,
    IReadOnlyList<AdminReturnLineResponse> Lines);
