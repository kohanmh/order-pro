
using OrderPro.Modules.Finance.Domain.Wallets;
namespace OrderPro.Modules.Finance.Domain.WalletTopUpRequests;

public static class WalletTopUpErrors
{
    public static readonly Error IdentifiersRequired =
        Error.Problem("WalletTopUps.IdentifiersRequired", "Top-up identifiers are required");

    public static readonly Error InvalidAmount =
        Error.Problem("WalletTopUps.InvalidAmount", "Top-up amount must be positive");

    public static readonly Error InvalidIdentity =
        Error.Problem("WalletTopUps.InvalidIdentity", "Invalid idempotency identity");

    public static readonly Error InvalidReceiptKey =
        Error.Problem("WalletTopUps.InvalidReceiptKey", "Receipt object key is invalid");

    public static readonly Error AlreadyReviewed =
        Error.Problem("WalletTopUps.AlreadyReviewed", "topup_already_reviewed");

    public static readonly Error InvalidTransaction =
        Error.Problem("WalletTransactions.InvalidValues", "Wallet transaction values are invalid");

    public static readonly Error NotFound =
        Error.NotFound("WalletTopUps.NotFound", "Wallet top-up was not found");

    public static readonly Error ReceiptNotFound =
        Error.NotFound("WalletTopUps.ReceiptNotFound", "Receipt was not found");

    public static readonly Error ReceiptInvalid =
        Error.Problem("WalletTopUps.ReceiptInvalid", "receipt_invalid");

    public static readonly Error ReceiptTooLarge =
        Error.Problem("WalletTopUps.ReceiptTooLarge", "receipt_too_large");

    public static readonly Error ReceiptStoreUnavailable =
        Error.Problem("WalletTopUps.ReceiptStoreUnavailable", "Receipt storage is unavailable");

    public static readonly Error IdempotencyConflict =
        Error.Conflict("WalletTopUps.IdempotencyConflict", "The idempotency key belongs to another top-up operation");

    public static readonly Error WriteConflict =
        Error.Conflict("WalletTopUps.WriteConflict", "A concurrent finance write was detected");

    public static readonly Error ConcurrencyConflict =
        Error.Problem("WalletTopUps.ConcurrencyConflict", "Row version changed");

    public static readonly Error InvalidRowVersion =
        Error.Problem("WalletTopUps.InvalidRowVersion", "Invalid row version");
}
