namespace OrderPro.Modules.MarketingIntel.Application.ContentDrafts.Queries.ListAdminContentDrafts;

public sealed record AdminContentDraftItemResponse(
    Guid Id,
    string Title,
    string Body,
    string PolicyFlagsJson,
    bool Approved,
    ContentDraftCampaignRef? Campaign,
    ContentDraftUserRef? CreatedBy,
    ContentDraftUserRef? ApprovedBy,
    DateTime? ApprovedAtUtc,
    DateTime CreatedAtUtc);
