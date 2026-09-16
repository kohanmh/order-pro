namespace OrderPro.Modules.Ordering.Application.Admin;

public sealed record AdminRouteStopResponse(
    Guid Id,
    Guid RouteId,
    Guid OrderId,
    int Sequence,
    string Status,
    string DeliveryAddressSnapshot,
    string RecipientName,
    string RecipientPhone);
