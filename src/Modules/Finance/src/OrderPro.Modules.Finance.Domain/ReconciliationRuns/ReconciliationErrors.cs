
namespace OrderPro.Modules.Finance.Domain.ReconciliationRuns;

public static class ReconciliationErrors
{
    public static readonly Error NotFound =
        Error.NotFound("Reconciliation.NotFound", "Reconciliation run was not found");

    public static readonly Error IssueNotFound =
        Error.NotFound("Reconciliation.IssueNotFound", "Reconciliation issue was not found");

    public static readonly Error InvalidActor =
        Error.Problem("Reconciliation.InvalidActor", "Actor is required");

    public static readonly Error InvalidNote =
        Error.Problem("Reconciliation.InvalidNote", "Resolution note is required");

    public static readonly Error AlreadyResolved =
        Error.Problem("Reconciliation.AlreadyResolved", "Issue is already resolved");

    public static readonly Error InvalidRowVersion =
        Error.Problem("Reconciliation.InvalidRowVersion", "Invalid row version");

    public static readonly Error ConcurrencyConflict =
        Error.Problem("Reconciliation.ConcurrencyConflict", "Row version changed");

    public static readonly Error WriteConflict =
        Error.Conflict("Reconciliation.WriteConflict", "A concurrent finance write was detected");
}
