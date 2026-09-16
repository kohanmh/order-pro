using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Finance.Domain;

public static class FinanceErrors
{
    public static readonly Error ConcurrencyConflict =
        Error.Problem("Finance.ConcurrencyConflict", "Row version changed");

    public static readonly Error InvalidRowVersion =
        Error.Problem("Finance.InvalidRowVersion", "Invalid row version");

    public static readonly Error IdempotencyConflict =
        Error.Conflict("Finance.IdempotencyConflict", "The idempotency key belongs to another operation");

    public static readonly Error WriteConflict =
        Error.Conflict("Finance.WriteConflict", "A concurrent finance write was detected");
}
