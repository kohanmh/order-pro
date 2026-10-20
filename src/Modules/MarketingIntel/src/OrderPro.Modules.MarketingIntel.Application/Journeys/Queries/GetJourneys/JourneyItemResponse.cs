namespace OrderPro.Modules.MarketingIntel.Application.Journeys.Queries.GetJourneys;

public sealed record JourneyItemResponse(Guid Id, string Name, string TriggerType, bool IsActive);
