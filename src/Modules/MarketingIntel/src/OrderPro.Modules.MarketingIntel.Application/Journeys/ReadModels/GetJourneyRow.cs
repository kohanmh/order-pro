namespace OrderPro.Modules.MarketingIntel.Application.Journeys.ReadModels;

public sealed record GetJourneyRow(
    Guid Id,
    string Name,
    string DefinitionJson,
    string TriggerType,
    Guid? LinkedCampaignId,
    string? CampaignName,
    bool IsActive,
    DateTime CreatedAtUtc);
