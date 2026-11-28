using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.Domain.Visitors;

public static class VisitorErrors
{
    public static readonly Error InvalidIdentity =
        Error.Problem("Visitors.InvalidIdentity", "Visitor identity is invalid");

    public static readonly Error InvalidText =
        Error.Problem("Visitors.InvalidText", "Required text is invalid");

    public static readonly Error UserAlreadyExists =
        Error.Conflict("Visitors.UserAlreadyExists", "Visitor already exists for this user");

    public static readonly Error CodeAlreadyExists =
        Error.Conflict("Visitors.CodeAlreadyExists", "Visitor code already exists");

    public static Error NotFound(Guid visitorId) =>
        Error.NotFound("Visitors.NotFound", $"The visitor with the identifier {visitorId} was not found");

    public static readonly Error NotActive =
        Error.NotFound("Visitors.NotActive", "Active visitor profile was not found.");

    public static readonly Error InvalidLocation =
        Error.Problem("Visitors.InvalidLocation", "Visitor location payload is invalid.");

    public static readonly Error InvalidLocationHistoryRange =
        Error.Problem(
            "Visitors.InvalidLocationHistoryRange",
            "Location history range must be valid and cannot exceed 31 days.");

    public static readonly Error NotificationUnavailable =
        Error.Problem("Visitors.NotificationUnavailable", "Visitor notification service is unavailable.");
}
