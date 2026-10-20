namespace OrderPro.Modules.MarketingIntel.Application.Journeys.Queries.GetJourney;

public sealed record JourneyResponse(
    Guid Id,
    string Name,
    string TriggerType,
    bool IsActive,
    string DefinitionJson,
    JourneyNamedRef? Campaign,
    DateTime CreatedAtUtc);
