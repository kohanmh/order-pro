namespace OrderPro.Modules.MarketingIntel.Application.ContentDrafts.Queries.ListContentDrafts;

public sealed record ListedDraft(
    Guid Id,
    Guid CampaignId,
    string Title,
    DateTime CreatedAtUtc,
    bool Approved,
    Guid? ApprovedBy,
    DateTime? ApprovedAtUtc);
