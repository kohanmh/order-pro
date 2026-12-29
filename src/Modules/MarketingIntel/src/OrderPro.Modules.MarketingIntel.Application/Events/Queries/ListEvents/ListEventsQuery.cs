using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Events.Queries.ListEvents;

public sealed record ListEventsQuery(int Take, string? EventType = null, string SearchTerm = "") : IQuery<IReadOnlyList<ListedEvent>>;
