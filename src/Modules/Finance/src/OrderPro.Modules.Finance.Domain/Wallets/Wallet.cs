using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Finance.Domain.Wallets;

public enum WalletOperationType
{
    WalletOpened = 1,
    Debited = 2,
    Refunded = 3,
    Deposited = 4,
    Withdrawn = 5
}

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
}

public sealed class Wallet : Entity
{
    private Wallet()
    {
    }

    public Guid Id { get; private set; }
    public Guid CustomerId { get; private set; }
    public long BalanceMinorUnits { get; private set; }
    public bool IsActive { get; private set; } = true;
    public byte[] RowVersion { get; private set; } = [];

    public static Result<Wallet> Open(Guid customerId, long openingBalance)
    {
        if (customerId == Guid.Empty)
        {
            return Result.Failure<Wallet>(WalletErrors.IdentifiersRequired);
        }

        if (openingBalance < 0)
        {
            return Result.Failure<Wallet>(WalletErrors.InvalidBalance);
        }

        return new Wallet
        {
            Id = Guid.NewGuid(),
            CustomerId = customerId,
            BalanceMinorUnits = openingBalance,
            IsActive = true
        };
    }

    public Result Debit(long amount)
    {
        Result valid = Validate(amount);
        if (valid.IsFailure)
        {
            return valid;
        }

        if (!IsActive)
        {
            return Result.Failure(WalletErrors.Inactive);
        }

        if (amount > BalanceMinorUnits)
        {
            return Result.Failure(WalletErrors.InsufficientBalance);
        }

        BalanceMinorUnits -= amount;
        return Result.Success();
    }

    public Result Refund(long amount)
    {
        Result valid = Validate(amount);
        if (valid.IsFailure)
        {
            return valid;
        }

        BalanceMinorUnits += amount;
        return Result.Success();
    }

    public Result Deposit(long amount)
    {
        Result valid = Validate(amount);
        if (valid.IsFailure)
        {
            return valid;
        }

        if (!IsActive)
        {
            return Result.Failure(WalletErrors.Inactive);
        }

        BalanceMinorUnits += amount;
        return Result.Success();
    }

    private static Result Validate(long amount)
    {
        if (amount <= 0)
        {
            return Result.Failure(WalletErrors.InvalidAmount);
        }

        return Result.Success();
    }
}

public sealed class WalletLedger
{
    private WalletLedger()
    {
    }

    public Guid Id { get; private set; }
    public Guid CustomerId { get; private set; }
    public Guid OrderId { get; private set; }
    public WalletOperationType Operation { get; private set; }
    public long AmountMinorUnits { get; private set; }
    public string IdempotencyKey { get; private set; } = string.Empty;
    public DateTime OccurredAtUtc { get; private set; }

    public static Result<WalletLedger> Record(
        Guid customerId,
        Guid orderId,
        WalletOperationType operation,
        long amount,
        string idempotencyKey,
        DateTime occurredAtUtc)
    {
        if (customerId == Guid.Empty || amount < 0)
        {
            return Result.Failure<WalletLedger>(WalletErrors.InvalidAmount);
        }

        Result<string> key = FinanceText.Required(idempotencyKey, 160, WalletErrors.InvalidIdempotencyKey);
        if (key.IsFailure)
        {
            return Result.Failure<WalletLedger>(key.Error);
        }

        return new WalletLedger
        {
            Id = Guid.NewGuid(),
            CustomerId = customerId,
            OrderId = orderId,
            Operation = operation,
            AmountMinorUnits = amount,
            IdempotencyKey = key.Value,
            OccurredAtUtc = occurredAtUtc
        };
    }
}
