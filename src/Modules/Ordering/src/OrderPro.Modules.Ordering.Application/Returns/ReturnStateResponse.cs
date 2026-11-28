

namespace OrderPro.Modules.Ordering.Application.Returns;

public sealed record ReturnStateResponse(
    Guid ReturnId,
    string Status,
    string RowVersion,
    bool IsReplay);
