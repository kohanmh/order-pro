

namespace OrderPro.Modules.Ordering.Application.Admin;

public sealed record AdminExceptionResponse(
    Guid Id,
    Guid OrderLineId,
    string ExceptionType,
    int Quantity,
    string Status,
    string Description,
    DateTime CreatedAtUtc);
