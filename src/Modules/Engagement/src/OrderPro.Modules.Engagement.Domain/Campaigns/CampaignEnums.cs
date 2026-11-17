using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.Domain.Campaigns;

public enum CampaignAudienceKind
{
    All = 1,
    CustomerCategories = 2,
    StoreCategories = 3,
    MixedCategories = 4,
    Segment = 5
}

public enum CampaignStatus
{
    Draft = 1,
    Queued = 2,
    Sending = 3,
    Sent = 4,
    Partial = 5,
    Failed = 6,
    NoRecipients = 7
}

public enum CampaignRecipientStatus
{
    Pending = 1,
    Sending = 2,
    Sent = 3,
    Failed = 4
}

public enum PushMediaKind
{
    None = 1,
    Image = 2,
    Animation = 3,
    Video = 4
}

public static class PushCampaignAdminAuthorization
{
    public const string AdminRole = "engagement-admin";
    public const string SendRole = "engagement-push-send";

    public static bool CanQueue(Func<string, bool> isInRole) => isInRole(AdminRole) && isInRole(SendRole);
}

public static class CampaignAudienceSelectionPolicy
{
    public static Result Validate(
        CampaignAudienceKind kind,
        int customerCategoryCount,
        int storeCategoryCount,
        bool confirmBroadcast)
    {
        bool valid = kind switch
        {
            CampaignAudienceKind.All => confirmBroadcast && customerCategoryCount == 0 && storeCategoryCount == 0,
            CampaignAudienceKind.CustomerCategories => customerCategoryCount > 0 && storeCategoryCount == 0,
            CampaignAudienceKind.StoreCategories => storeCategoryCount > 0 && customerCategoryCount == 0,
            CampaignAudienceKind.MixedCategories => customerCategoryCount > 0 && storeCategoryCount > 0,
            CampaignAudienceKind.Segment => customerCategoryCount == 0 && storeCategoryCount == 0,
            _ => false
        };

        return valid ? Result.Success() : Result.Failure(CampaignErrors.InvalidAudience);
    }
}
