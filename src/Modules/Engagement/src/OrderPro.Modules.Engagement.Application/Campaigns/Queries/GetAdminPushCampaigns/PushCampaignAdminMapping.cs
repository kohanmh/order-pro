
using OrderPro.Modules.Engagement.Domain.PushCampaigns;
namespace OrderPro.Modules.Engagement.Application.Campaigns.Queries.GetAdminPushCampaigns;

internal static class PushCampaignAdminMapping
{
    public static PushCampaignAdminResponse ToResponse(PushCampaignAdminRow row) =>
        new(
            row.Id,
            row.Title,
            ToPersianAudience(row.AudienceKind),
            row.MediaKind ?? nameof(PushMediaKind.None),
            ToPersianStatus(row.Status),
            row.RecipientCount,
            row.SubscriptionCount,
            row.SentCount,
            row.FailedCount,
            row.CreatedAtUtc,
            Convert.ToBase64String(row.RowVersion ?? []));

    private static string ToPersianAudience(string? value)
    {
        if (!Enum.TryParse(value, true, out CampaignAudienceKind kind))
        {
            return value ?? string.Empty;
        }

        return kind switch
        {
            CampaignAudienceKind.All => "همه کاربران دارای اشتراک فعال",
            CampaignAudienceKind.CustomerCategories => "گروه\u200Cهای منتخب مشتری",
            CampaignAudienceKind.StoreCategories => "گروه\u200Cهای منتخب فروشگاه",
            CampaignAudienceKind.MixedCategories => "گروه\u200Cهای مشتری یا فروشگاه",
            CampaignAudienceKind.Segment => "سگمنت",
            _ => kind.ToString()
        };
    }

    private static string ToPersianStatus(string? value)
    {
        if (!Enum.TryParse(value, true, out CampaignStatus status))
        {
            return value ?? string.Empty;
        }

        return status switch
        {
            CampaignStatus.Draft => "پیش\u200Cنویس",
            CampaignStatus.Queued => "در صف ارسال",
            CampaignStatus.Sending => "در حال ارسال",
            CampaignStatus.Sent => "ارسال\u200Cشده",
            CampaignStatus.Partial => "ارسال ناقص",
            CampaignStatus.Failed => "ناموفق",
            CampaignStatus.NoRecipients => "بدون گیرنده",
            _ => status.ToString()
        };
    }
}

internal sealed record PushCampaignAdminRow(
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
    byte[] RowVersion);
