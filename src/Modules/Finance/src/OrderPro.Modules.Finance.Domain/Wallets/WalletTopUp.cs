using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Finance.Domain.Wallets;

public enum WalletTopUpStatus
{
    Pending,
    Approved,
    Rejected
}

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

public sealed class WalletTopUpRequest : Entity
{
    private WalletTopUpRequest()
    {
    }

    public Guid Id { get; private set; }
    public Guid WalletId { get; private set; }
    public Guid CustomerId { get; private set; }
    public Guid RequestedBy { get; private set; }
    public long AmountMinorUnits { get; private set; }
    public string ReferenceNumber { get; private set; } = string.Empty;
    public string? ReceiptObjectKey { get; private set; }
    public string Note { get; private set; } = string.Empty;
    public WalletTopUpStatus Status { get; private set; }
    public Guid? ReviewedBy { get; private set; }
    public DateTime? ReviewedAtUtc { get; private set; }
    public string ReviewNote { get; private set; } = string.Empty;
    public string IdempotencyKey { get; private set; } = string.Empty;
    public string RequestFingerprint { get; private set; } = string.Empty;
    public string ReviewIdempotencyKey { get; private set; } = string.Empty;
    public string ReviewFingerprint { get; private set; } = string.Empty;
    public DateTime CreatedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public Wallet Wallet { get; private set; } = null!;

    public static Result<WalletTopUpRequest> Submit(
        Guid walletId,
        Guid customerId,
        Guid actorId,
        long amount,
        string reference,
        string? receiptKey,
        string note,
        string key,
        string fingerprint,
        DateTime now)
    {
        if (walletId == Guid.Empty || customerId == Guid.Empty || actorId == Guid.Empty)
        {
            return Result.Failure<WalletTopUpRequest>(WalletTopUpErrors.IdentifiersRequired);
        }

        if (amount <= 0)
        {
            return Result.Failure<WalletTopUpRequest>(WalletTopUpErrors.InvalidAmount);
        }

        Result<string> idempotencyKey = FinanceText.Required(key, 160, WalletTopUpErrors.InvalidIdentity);
        if (idempotencyKey.IsFailure)
        {
            return Result.Failure<WalletTopUpRequest>(idempotencyKey.Error);
        }

        Result<string> requestFingerprint = FinanceText.Fingerprint(fingerprint, WalletTopUpErrors.InvalidIdentity);
        if (requestFingerprint.IsFailure)
        {
            return Result.Failure<WalletTopUpRequest>(requestFingerprint.Error);
        }

        Result<string?> objectKey = ReceiptKey(receiptKey);
        if (objectKey.IsFailure)
        {
            return Result.Failure<WalletTopUpRequest>(objectKey.Error);
        }

        return new WalletTopUpRequest
        {
            Id = Guid.NewGuid(),
            WalletId = walletId,
            CustomerId = customerId,
            RequestedBy = actorId,
            AmountMinorUnits = amount,
            ReferenceNumber = (reference ?? string.Empty).Trim(),
            ReceiptObjectKey = objectKey.Value,
            Note = (note ?? string.Empty).Trim(),
            IdempotencyKey = idempotencyKey.Value,
            RequestFingerprint = requestFingerprint.Value,
            CreatedAtUtc = now
        };
    }

    public Result Review(bool approve, Guid reviewer, string note, string key, string fingerprint, DateTime now)
    {
        if (Status != WalletTopUpStatus.Pending)
        {
            return Result.Failure(WalletTopUpErrors.AlreadyReviewed);
        }

        Result<string> reviewKey = FinanceText.Required(key, 160, WalletTopUpErrors.InvalidIdentity);
        if (reviewKey.IsFailure)
        {
            return reviewKey;
        }

        Result<string> reviewFingerprint = FinanceText.Fingerprint(fingerprint, WalletTopUpErrors.InvalidIdentity);
        if (reviewFingerprint.IsFailure)
        {
            return reviewFingerprint;
        }

        Status = approve ? WalletTopUpStatus.Approved : WalletTopUpStatus.Rejected;
        ReviewedBy = reviewer;
        ReviewedAtUtc = now;
        ReviewNote = (note ?? string.Empty).Trim();
        ReviewIdempotencyKey = reviewKey.Value;
        ReviewFingerprint = reviewFingerprint.Value;
        return Result.Success();
    }

    private static Result<string?> ReceiptKey(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return Result.Success<string?>(null);
        }

        string key = value.Trim().Replace('\\', '/');
        if (key.Length > 500
            || !key.StartsWith("wallet_receipts/", StringComparison.Ordinal)
            || key.Contains("..", StringComparison.Ordinal)
            || key.Contains('\0'))
        {
            return Result.Failure<string?>(WalletTopUpErrors.InvalidReceiptKey);
        }

        return key;
    }
}

public sealed class WalletTransaction : Entity
{
    private WalletTransaction()
    {
    }

    public Guid Id { get; private set; }
    public Guid WalletId { get; private set; }
    public Guid CustomerId { get; private set; }
    public WalletOperationType TransactionType { get; private set; }
    public long AmountMinorUnits { get; private set; }
    public long BalanceAfterMinorUnits { get; private set; }
    public Guid? OrderId { get; private set; }
    public Guid? TopUpRequestId { get; private set; }
    public string Description { get; private set; } = string.Empty;
    public Guid? CreatedBy { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    public bool IsCredit =>
        TransactionType is WalletOperationType.WalletOpened or WalletOperationType.Refunded or WalletOperationType.Deposited;

    public long SignedAmount => IsCredit ? AmountMinorUnits : -AmountMinorUnits;

    public static Result<WalletTransaction> Record(
        Guid walletId,
        Guid customerId,
        WalletOperationType type,
        long amount,
        long balance,
        Guid? orderId,
        Guid? topUpRequestId,
        string description,
        Guid? actorId,
        DateTime now)
    {
        if (amount <= 0 || balance < 0)
        {
            return Result.Failure<WalletTransaction>(WalletTopUpErrors.InvalidTransaction);
        }

        return new WalletTransaction
        {
            Id = Guid.NewGuid(),
            WalletId = walletId,
            CustomerId = customerId,
            TransactionType = type,
            AmountMinorUnits = amount,
            BalanceAfterMinorUnits = balance,
            OrderId = orderId,
            TopUpRequestId = topUpRequestId,
            Description = (description ?? string.Empty).Trim(),
            CreatedBy = actorId,
            CreatedAtUtc = now
        };
    }
}

public static class WalletTopUpInputPolicy
{
    public const int MaxReceiptFileSize = 5 * 1024 * 1024;
    private static readonly byte[] PngSignature = [137, 80, 78, 71, 13, 10, 26, 10];

    public static Result<long> TomanToRial(decimal amountToman)
    {
        if (amountToman <= 0 || decimal.Round(amountToman, 2) != amountToman)
        {
            return Result.Failure<long>(WalletTopUpErrors.InvalidAmount);
        }

        return decimal.ToInt64(amountToman * 10m);
    }

    public static Result<long> LegacyAmountToRial(decimal legacyAmountToman) => TomanToRial(legacyAmountToman);

    public static string? ValidateReceipt(string? fileName, ReadOnlySpan<byte> content)
    {
        if (string.IsNullOrWhiteSpace(fileName) && content.IsEmpty)
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(fileName) || content.IsEmpty)
        {
            return "receipt_invalid";
        }

        if (content.Length > MaxReceiptFileSize)
        {
            return "receipt_too_large";
        }

        string extension = Path.GetExtension(fileName).ToLowerInvariant();
        bool valid = extension switch
        {
            ".png" => content.Length >= 8 && content[..8].SequenceEqual(PngSignature),
            ".jpg" or ".jpeg" => content.Length >= 4 && content[0] == 0xff && content[1] == 0xd8 && content[^2] == 0xff && content[^1] == 0xd9,
            ".webp" => content.Length >= 12 && content[..4].SequenceEqual("RIFF"u8) && content.Slice(8, 4).SequenceEqual("WEBP"u8),
            _ => false
        };
        return valid ? null : "receipt_invalid";
    }

    public static Error? ValidateReceiptError(string? fileName, ReadOnlySpan<byte> content) =>
        ValidateReceipt(fileName, content) switch
        {
            null => null,
            "receipt_too_large" => WalletTopUpErrors.ReceiptTooLarge,
            _ => WalletTopUpErrors.ReceiptInvalid
        };

    public static string? DetectExtension(string? fileName, ReadOnlySpan<byte> content)
    {
        if (ValidateReceipt(fileName, content) is not null)
        {
            return null;
        }

        string extension = Path.GetExtension(fileName!).ToLowerInvariant();
        return extension is ".png" or ".jpg" or ".jpeg" or ".webp" ? extension : null;
    }
}

public static class WalletFinancialVisibilityPolicy
{
    public static bool CanSee(
        Guid actorId,
        bool customerAdmin,
        Guid? createdBy,
        Guid? orderId,
        IReadOnlySet<Guid>? accessibleOrderIds = null) =>
        customerAdmin
        || createdBy == actorId
        || orderId.HasValue && accessibleOrderIds?.Contains(orderId.Value) == true;
}

public static class WalletReceiptPathPolicy
{
    public static string? Normalize(string? path)
    {
        string value = (path ?? string.Empty).Trim().Replace('\\', '/').TrimStart('/');
        if (value.StartsWith("wallet_receipts/", StringComparison.OrdinalIgnoreCase))
        {
            value = value[16..];
        }

        string[] segments = value.Split('/', StringSplitOptions.RemoveEmptyEntries);
        return segments.Length == 0 || segments.Any(x => x is "." or ".." || x.Any(char.IsControl))
            ? null
            : "wallet_receipts/" + string.Join('/', segments);
    }
}

public static class WalletFundingPolicy
{
    public static bool IsValid(bool usesCustomerCredit, bool usesWallet) => !(usesCustomerCredit && usesWallet);
}

public static class WalletTransactionFilterPolicy
{
    public static WalletOperationType? Parse(string? value) =>
        Enum.TryParse(value, true, out WalletOperationType parsed) ? parsed : null;
}
