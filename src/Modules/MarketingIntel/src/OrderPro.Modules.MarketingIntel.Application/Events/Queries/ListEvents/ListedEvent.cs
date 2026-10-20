namespace OrderPro.Modules.MarketingIntel.Application.Events.Queries.ListEvents;

public sealed record ListedEvent(
    Guid Id,
    string Name,
    EventNamedRef? User,
    EventNamedRef? Customer,
    EventNamedRef? Store,
    string Source,
    DateTime OccurredAtUtc);
