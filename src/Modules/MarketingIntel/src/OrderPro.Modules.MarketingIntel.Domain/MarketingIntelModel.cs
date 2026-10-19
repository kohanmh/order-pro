using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.MarketingIntel.Domain;

public static class MarketingIntelErrors
{
    public static readonly Error Invalid =
        Error.Problem("MarketingIntel.Invalid", "The marketing intelligence request is invalid");

    public static readonly Error NotFound =
        Error.NotFound("MarketingIntel.NotFound", "The marketing intelligence record was not found");

    public static readonly Error InvalidTransition =
        Error.Problem("MarketingIntel.InvalidTransition", "The campaign cannot move to that status");

    public static readonly Error ChannelBlocked =
        Error.Problem("MarketingIntel.ChannelBlocked", "The channel is stopped by the kill switch");

    public static readonly Error Conflict =
        Error.Conflict("MarketingIntel.Conflict", "The marketing intelligence record already exists");

    public static readonly Error InvalidCursor =
        Error.Problem("MarketingIntel.InvalidCursor", "The marketing intelligence cursor is invalid");

    public static readonly Error TransactionalLocked =
        Error.Problem(
            "MarketingIntel.TransactionalLocked",
            "Transactional consent cannot be changed");

}

public enum IntelChannel
{
    Push = 1,
    Sms = 2,
    Email = 3,
    Web = 4
}

public enum CampaignStatus
{
    Draft = 1,
    PendingApproval = 2,
    Approved = 3,
    Running = 4,
    Stopped = 5,
    Completed = 6
}

public enum ConsentPurpose
{
    Transactional = 1,
    Marketing = 2,
    Personalization = 3,
    Analytics = 4
}

public enum ConsentDecision
{
    Granted = 1,
    Denied = 2
}

public enum AssignmentVariant
{
    Treatment = 1,
    Control = 2
}

public enum ContentVariant
{
    A = 1,
    B = 2
}

public enum KillScope
{
    All = 1,
    Push = 2,
    Sms = 3,
    Email = 4
}

public enum EventSource
{
    Server = 1,
    Client = 2
}

public enum JourneyTriggerType
{
    AbandonedCart = 1,
    RepeatPurchase = 2,
    Winback = 3,
    SegmentEnter = 4,
    Onboarding = 5,
    Vip = 6
}
