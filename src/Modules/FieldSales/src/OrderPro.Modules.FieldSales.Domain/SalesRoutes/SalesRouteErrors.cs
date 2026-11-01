using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.Domain.SalesRoutes;

public static class SalesRouteErrors
{
    public static Error NotFound(Guid routeId) =>
        Error.NotFound("SalesRoutes.NotFound", $"The sales route with the identifier {routeId} was not found");

    public static readonly Error InvalidText =
        Error.Problem("SalesRoutes.InvalidText", "Required text is invalid");

    public static readonly Error InvalidPolicy =
        Error.Problem("SalesRoutes.InvalidPolicy", "Verification policy is invalid");

    public static readonly Error CodeAlreadyExists =
        Error.Conflict("SalesRoutes.CodeAlreadyExists", "Sales route code already exists");

    public static readonly Error IdentifiersRequired =
        Error.Problem("RouteVisits.IdentifiersRequired", "Visit identifiers are required");

    public static readonly Error ClosedVisit =
        Error.Problem("RouteVisits.ClosedVisit", "closed_visit");

    public static readonly Error VisitInProgressCannotDelete =
        Error.Problem("RouteVisits.InProgressCannotDelete", "in_progress_visit_cannot_be_deleted");

    public static readonly Error AlreadyCompleted =
        Error.Problem("RouteVisits.AlreadyCompleted", "visit_already_completed");

    public static readonly Error InvalidOutcome =
        Error.Problem("RouteVisits.InvalidOutcome", "Invalid visit outcome");

    public static readonly Error InvalidVisitActivity =
        Error.Problem("RouteVisits.InvalidActivity", "Visit activity is invalid");

    public static readonly Error OrderRequired =
        Error.Problem("RouteVisits.OrderRequired", "Assisted order is required when outcome is ordered");

    public static readonly Error OrderMismatch =
        Error.Problem("RouteVisits.OrderMismatch", "Assisted order does not match this visit");

    public static readonly Error SupervisorRequired =
        Error.Problem("RouteVisits.SupervisorRequired", "Supervisor is required");

    public static readonly Error OnlyUnverifiedCanOverride =
        Error.Problem("RouteVisits.OnlyUnverifiedCanOverride", "only_unverified_visit_can_be_overridden");

    public static readonly Error InvalidOverrideReason =
        Error.Problem("RouteVisits.InvalidOverrideReason", "Override reason is invalid");

    public static readonly Error RouteAndStoreRequired =
        Error.Problem("RouteStores.RouteAndStoreRequired", "Route and store are required");

    public static readonly Error InvalidSequence =
        Error.Problem("RouteStores.InvalidSequence", "Sequence cannot be negative");

    public static readonly Error CustomerRequired =
        Error.Problem("RouteStores.CustomerRequired", "Customer is required");

    public static readonly Error InvalidCoordinates =
        Error.Problem("RouteStores.InvalidCoordinates", "Coordinates are invalid");

    public static readonly Error VerificationReferenceTooLong =
        Error.Problem("RouteStores.VerificationReferenceTooLong", "Store verification reference is too long");

    public static readonly Error InvalidCadence =
        Error.Problem("RouteSchedules.InvalidCadence", "Invalid route cadence");

    public static readonly Error RouteOrVisitorRequired =
        Error.Problem("ScheduleExceptions.RouteOrVisitorRequired", "Route or visitor is required");

    public static readonly Error ReasonTooLong =
        Error.Problem("ScheduleExceptions.ReasonTooLong", "Reason is too long");

    public static Error VisitNotFound(Guid visitId) =>
        Error.NotFound("RouteVisits.NotFound", $"The visit with the identifier {visitId} was not found");

    public static Error RouteStoreNotFound(Guid id) =>
        Error.NotFound("RouteStores.NotFound", $"The route store with the identifier {id} was not found");

    public static Error ScheduleNotFound(Guid id) =>
        Error.NotFound("RouteSchedules.NotFound", $"The route schedule with the identifier {id} was not found");

    public static Error ExceptionNotFound(Guid id) =>
        Error.NotFound("ScheduleExceptions.NotFound", $"The schedule exception with the identifier {id} was not found");

    public static readonly Error TrustedStoreMissing =
        Error.Problem("RouteVisits.TrustedStoreMissing", "trusted_store_projection_missing");

    public static readonly Error InvalidAction =
        Error.Problem("ScheduleExceptions.InvalidAction", "Schedule exception action is invalid");

    public static readonly Error StoreNotOnRoute =
        Error.Problem("RouteVisits.StoreNotOnRoute", "Store is not an active stop on the route");

    public static readonly Error CustomerMismatch =
        Error.Problem("RouteVisits.CustomerMismatch", "Customer does not match the route store stop");

    public static readonly Error ScheduleExceptionSkip =
        Error.Problem("RouteVisits.ScheduleExceptionSkip", "Schedule exception skips visits for this day");

    public static readonly Error VisitorNotScheduled =
        Error.Problem("RouteVisits.VisitorNotScheduled", "Visitor is not scheduled for this route on the visit date");
}
