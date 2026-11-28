
using OrderPro.Modules.Finance.Domain;
using OrderPro.Modules.Finance.Domain.Wallets;
namespace OrderPro.Modules.Finance.Domain.WalletTopUpRequests;

public sealed class WalletTopUpRequest : AggregateRoot
{
    private WalletTopUpRequest()
    {
    }
    private WalletTopUpRequest(
        Guid id,
        Guid walletId,
        Guid customerId,
        Guid requestedBy,
        long amount,
        string reference,
        string? receiptObjectKey,
        string note,
        string idempotencyKey,
        string requestFingerprint,
        DateTime now) : base(id)
    {
        WalletId = walletId;
        CustomerId = customerId;
        RequestedBy = requestedBy;
        AmountMinorUnits = amount;
        ReferenceNumber = reference;
        ReceiptObjectKey = receiptObjectKey;
        Note = note;
        IdempotencyKey = idempotencyKey;
        RequestFingerprint = requestFingerprint;
        CreatedAtUtc = now;
    }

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

        return new WalletTopUpRequest(
            Guid.NewGuid(),
            walletId,
            customerId,
            actorId,
            amount,
            (reference ?? string.Empty).Trim(),
            objectKey.Value,
            (note ?? string.Empty).Trim(),
            idempotencyKey.Value,
            requestFingerprint.Value,
            now);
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
