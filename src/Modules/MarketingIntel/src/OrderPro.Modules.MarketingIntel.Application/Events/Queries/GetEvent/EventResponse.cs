using OrderPro.Modules.MarketingIntel.Application.Events.Queries.ListEvents;

namespace OrderPro.Modules.MarketingIntel.Application.Events.Queries.GetEvent;

public sealed record EventResponse(
    Guid Id,
    string Name,
    EventNamedRef? User,
    EventNamedRef? Customer,
    EventNamedRef? Store,
    string Source,
    string IdempotencyScope,
    string SessionKey,
    string PayloadJson,
    string? EventKey,
    DateTime OccurredAtUtc,
    DateTime CreatedAtUtc);
