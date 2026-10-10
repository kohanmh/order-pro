using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Engagement.Application.Campaigns.Queries.GetAdminPushCampaigns;

public sealed record GetAdminPushCampaignsQuery(int Page, int PageSize, string SearchTerm = "")
    : IQuery<PaginatedResult<PushCampaignAdminResponse>>;

public sealed record PushCampaignAdminResponse(
    Guid Id,
    string Title,
    string Body,
    string AudienceKind,
    string TargetPath,
    string? MediaObjectKey,
    string MediaKind,
    string? PosterObjectKey,
    string LastError,
    string Status,
    int RecipientCount,
    int SubscriptionCount,
    int SentCount,
    int FailedCount,
    DateTime CreatedAtUtc,
    string RowVersion,
    IReadOnlyList<Guid> CustomerCategoryIds,
    IReadOnlyList<Guid> StoreCategoryIds,
    Guid? SegmentId);
