using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Events.Queries.GetEvent;

public sealed record GetEventQuery(Guid Id) : IQuery<EventResponse>;
