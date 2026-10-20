using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Domain;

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
