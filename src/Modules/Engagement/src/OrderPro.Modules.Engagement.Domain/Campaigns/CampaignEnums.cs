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

public static class CampaignErrors
{
    public static readonly Error IdentifiersRequired =
        Error.Problem("Campaigns.IdentifiersRequired", "Campaign, tenant and actor identifiers are required");

    public static readonly Error InvalidTitle =
        Error.Problem("Campaigns.InvalidTitle", "Campaign title is required and must not exceed 120 characters");

    public static readonly Error InvalidBody =
        Error.Problem("Campaigns.InvalidBody", "Campaign body is required and must not exceed 1000 characters");

    public static readonly Error InvalidTargetPath =
        Error.Problem("Campaigns.InvalidTargetPath", "Only an internal application path is allowed");

    public static readonly Error MediaReferenceTooLong =
        Error.Problem("Campaigns.MediaReferenceTooLong", "Media object reference is too long");

    public static readonly Error PayloadTooLarge =
        Error.Problem("Campaigns.PayloadTooLarge", "Push payload exceeds the UTF-8 byte limit");

    public static readonly Error InvalidAudience =
        Error.Problem("Campaigns.InvalidAudience", "Campaign audience selection is invalid");

    public static readonly Error AudienceLocked =
        Error.Problem("Campaigns.AudienceLocked", "Audience cannot change after queueing");

    public static readonly Error InvalidAudienceSpecification =
        Error.Problem("Campaigns.InvalidAudienceSpecification", "Audience specification is invalid");

    public static readonly Error OnlyDraftCanEdit =
        Error.Problem("Campaigns.OnlyDraftCanEdit", "Only a draft campaign can be edited");

    public static readonly Error OnlyDraftCanDelete =
        Error.Problem("Campaigns.OnlyDraftCanDelete", "Only a draft campaign can be deleted");

    public static readonly Error OnlyDraftCanQueue =
        Error.Problem("Campaigns.OnlyDraftCanQueue", "Only a draft campaign can be queued");

    public static readonly Error NotQueued =
        Error.Problem("Campaigns.NotQueued", "Campaign is not queued for delivery");

    public static readonly Error InvalidSubscriptionCount =
        Error.Problem("Campaigns.InvalidSubscriptionCount", "Subscription count is invalid");

    public static readonly Error NotSending =
        Error.Problem("Campaigns.NotSending", "Campaign is not sending");

    public static readonly Error InvalidCompletionCounts =
        Error.Problem("Campaigns.InvalidCompletionCounts", "Campaign completion counts are invalid");

    public static readonly Error InvalidReceipt =
        Error.Problem("Campaigns.InvalidReceipt", "Campaign receipt is invalid");

    public static readonly Error RecipientIdentityRequired =
        Error.Problem("Campaigns.RecipientIdentityRequired", "Recipient identity is required");

    public static readonly Error LeaseRequired =
        Error.Problem("Campaigns.LeaseRequired", "A lease owner and duration are required");

    public static readonly Error NotClaimable =
        Error.Problem("Campaigns.NotClaimable", "Recipient is not claimable");

    public static readonly Error LeaseNotOwned =
        Error.Problem("Campaigns.LeaseNotOwned", "Delivery lease is not owned by the worker");

    public static readonly Error MediaTypeRequired =
        Error.Problem("Campaigns.MediaTypeRequired", "A media type is required for the selected file");

    public static readonly Error MediaFileRequired =
        Error.Problem("Campaigns.MediaFileRequired", "A campaign media file is required");

    public static readonly Error InvalidImage =
        Error.Problem("Campaigns.InvalidImage", "Campaign image must be a valid matching JPG, PNG or WebP file up to 8 MB");

    public static readonly Error InvalidAnimation =
        Error.Problem("Campaigns.InvalidAnimation", "Campaign animation must be an animated GIF or WebP file up to 15 MB");

    public static readonly Error InvalidVideo =
        Error.Problem("Campaigns.InvalidVideo", "Campaign video must be a valid matching MP4 or WebM file up to 50 MB");

    public static readonly Error InvalidPoster =
        Error.Problem("Campaigns.InvalidPoster", "Video poster must be a valid JPG, PNG or WebP file up to 8 MB");

    public static Error NotFound(Guid campaignId) =>
        Error.NotFound("Campaigns.NotFound", $"The campaign with the identifier {campaignId} was not found");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("Campaigns.ConcurrencyConflict", "Campaign changed since it was loaded");

    public static readonly Error CategoryValidationFailed =
        Error.Problem("Campaigns.CategoryValidationFailed", "A selected campaign category is inactive or does not exist");

    public static readonly Error SegmentRequired =
        Error.Problem("Campaigns.SegmentRequired", "A segment audience requires a valid segment identifier");

    public static readonly Error OperationConflict =
        Error.Conflict("Campaigns.OperationConflict", "Campaign mutation conflicted with another request");

    public static Error NotificationNotFound(Guid campaignId) =>
        Error.NotFound("Campaigns.NotificationNotFound", $"The notification with the identifier {campaignId} was not found");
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
