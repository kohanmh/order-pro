namespace OrderPro.Modules.MarketingIntel.Application.Journeys.ReadModels;

public sealed record GetJourneysRow(Guid Id, string Name, string TriggerType, bool IsActive);
