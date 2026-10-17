namespace OrderPro.Modules.Engagement.Application.Campaigns.Queries.GetAdminPushCampaigns;

public sealed record PushCampaignAdminResponse(
    Guid Id,
    string Title,
    string AudienceKind,
    string MediaKind,
    string Status,
    int RecipientCount,
    int SubscriptionCount,
    int SentCount,
    int FailedCount,
    DateTime CreatedAtUtc,
    string RowVersion);
