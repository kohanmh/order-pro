namespace OrderPro.Modules.MarketingIntel.Application.CampaignExecutions.ReadModels;

public sealed record ListOperationalCampaignExecutionsRow(Guid Id, string Status, string SkipReason, DateTime UpdatedAtUtc);
