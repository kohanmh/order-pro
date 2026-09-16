using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Finance.Domain.Wallets;

public static class WalletErrors
{
    public static readonly Error IdentifiersRequired =
        Error.Problem("Wallets.IdentifiersRequired", "Wallet and customer identifiers are required");

    public static readonly Error InvalidBalance =
        Error.Problem("Wallets.InvalidBalance", "Wallet balance cannot be negative");

    public static readonly Error InvalidAmount =
        Error.Problem("Wallets.InvalidAmount", "Amount must be positive");

    public static readonly Error Inactive =
        Error.Problem("Wallets.Inactive", "Wallet is inactive");

    public static readonly Error InsufficientBalance =
        Error.Problem("Wallets.InsufficientBalance", "Insufficient wallet balance");

    public static readonly Error InvalidIdempotencyKey =
        Error.Problem("Wallets.InvalidIdempotencyKey", "Idempotency key is invalid");

    public static Error NotFound(Guid id) =>
        Error.NotFound("Wallets.NotFound", $"The wallet with the identifier {id} was not found");

    public static readonly Error WalletNotFound =
        Error.NotFound("Wallets.WalletNotFound", "Wallet was not found");

    public static readonly Error AlreadyExists =
        Error.Conflict("Wallets.AlreadyExists", "Wallet already exists");

    public static readonly Error IdempotencyConflict =
        Error.Conflict("Wallets.IdempotencyConflict", "The idempotency key belongs to another wallet operation");

    public static readonly Error WriteConflict =
        Error.Conflict("Wallets.WriteConflict", "A concurrent finance write was detected");
}
