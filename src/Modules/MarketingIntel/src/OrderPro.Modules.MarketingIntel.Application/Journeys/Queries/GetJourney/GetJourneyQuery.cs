using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Journeys.Queries.GetJourney;

public sealed record GetJourneyQuery(Guid Id) : IQuery<JourneyResponse>;
