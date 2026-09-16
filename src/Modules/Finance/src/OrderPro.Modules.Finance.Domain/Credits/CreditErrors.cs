using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Finance.Domain.Credits;

public static class CreditErrors
{
    public static readonly Error IdentifiersRequired =
        Error.Problem("Credits.IdentifiersRequired", "Account and customer identifiers are required");

    public static readonly Error InvalidTotals =
        Error.Problem("Credits.InvalidTotals", "Credit totals must fit within the credit limit");

    public static readonly Error InvalidAmount =
        Error.Problem("Credits.InvalidAmount", "Amount must be positive");

    public static readonly Error InsufficientCredit =
        Error.Problem("Credits.InsufficientCredit", "Insufficient customer credit");

    public static readonly Error CommitExceedsReserved =
        Error.Problem("Credits.CommitExceedsReserved", "The commit exceeds reserved credit");

    public static readonly Error ReleaseExceedsReserved =
        Error.Problem("Credits.ReleaseExceedsReserved", "The release exceeds reserved credit");

    public static readonly Error AdjustmentInvalid =
        Error.Problem("Credits.AdjustmentInvalid", "Adjusted credit must fit within the credit limit");

    public static readonly Error AdjustmentUnchanged =
        Error.Problem("Credits.AdjustmentUnchanged", "Adjusted credit must differ from the current value");

    public static readonly Error ReservationNotReserved =
        Error.Problem("Credits.ReservationNotReserved", "Only a reserved credit can be committed or released");

    public static readonly Error InvalidIdempotencyKey =
        Error.Problem("Credits.InvalidIdempotencyKey", "Idempotency key is invalid");

    public static Error NotFound(Guid id) =>
        Error.NotFound("Credits.NotFound", $"The credit account with the identifier {id} was not found");

    public static readonly Error AccountNotFound =
        Error.NotFound("Credits.AccountNotFound", "Credit account was not found");

    public static readonly Error ReservationNotFound =
        Error.NotFound("Credits.ReservationNotFound", "Credit reservation was not found");

    public static readonly Error AlreadyExists =
        Error.Conflict("Credits.AlreadyExists", "A credit account already exists");

    public static readonly Error IdempotencyConflict =
        Error.Conflict("Credits.IdempotencyConflict", "The idempotency key belongs to another operation");

    public static readonly Error WriteConflict =
        Error.Conflict("Credits.WriteConflict", "A concurrent finance write was detected");
}
