

namespace OrderPro.Modules.Ordering.Application.Admin;

public sealed record AdminRouteStopRouteRef(Guid Id, string Name);

public sealed record AdminRouteStopOrderRef(Guid Id, string Customer);

public sealed record AdminRouteStopResponse(
    Guid Id,
    AdminRouteStopRouteRef Route,
    AdminRouteStopOrderRef Order,
    string Status,
    string RecipientName,
    bool HasPhoto,
    bool HasSignature);
