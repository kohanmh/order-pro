namespace OrderPro.Modules.MarketingIntel.Application.ContentDrafts.ReadModels;

public sealed record ListAdminContentDraftsRow(
    Guid Id,
    string Title,
    string Body,
    string PolicyFlagsJson,
    bool Approved,
    Guid CampaignId,
    string? CampaignTitle,
    Guid? CreatedBy,
    Guid? ApprovedBy,
    DateTime? ApprovedAtUtc,
    DateTime CreatedAtUtc);
