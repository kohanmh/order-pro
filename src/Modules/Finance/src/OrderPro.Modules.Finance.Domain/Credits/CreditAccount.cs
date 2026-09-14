using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Finance.Domain.Credits;

public enum CreditReservationStatus
{
    Reserved = 1,
    Committed = 2,
    Released = 3
}

public enum CreditOperationType
{
    AccountOpened = 1,
    Reserved = 2,
    Committed = 3,
    Released = 4,
    Adjusted = 5
}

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
}

public sealed class CreditAccount : Entity
{
    private CreditAccount()
    {
    }

    public Guid Id { get; private set; }
    public Guid CustomerId { get; private set; }
    public long LimitMinorUnits { get; private set; }
    public long CommittedMinorUnits { get; private set; }
    public long ReservedMinorUnits { get; private set; }
    public byte[] RowVersion { get; private set; } = [];
    public long AvailableMinorUnits => LimitMinorUnits - CommittedMinorUnits - ReservedMinorUnits;

    public static Result<CreditAccount> Open(Guid customerId, long limitMinorUnits)
    {
        if (customerId == Guid.Empty)
        {
            return Result.Failure<CreditAccount>(CreditErrors.IdentifiersRequired);
        }

        if (limitMinorUnits < 0)
        {
            return Result.Failure<CreditAccount>(CreditErrors.InvalidTotals);
        }

        return new CreditAccount
        {
            Id = Guid.NewGuid(),
            CustomerId = customerId,
            LimitMinorUnits = limitMinorUnits
        };
    }

    public Result Reserve(long amount)
    {
        Result valid = ValidateAmount(amount);
        if (valid.IsFailure)
        {
            return valid;
        }

        if (amount > AvailableMinorUnits)
        {
            return Result.Failure(CreditErrors.InsufficientCredit);
        }

        ReservedMinorUnits += amount;
        return Result.Success();
    }

    public Result Commit(long amount)
    {
        Result valid = ValidateAmount(amount);
        if (valid.IsFailure)
        {
            return valid;
        }

        if (amount > ReservedMinorUnits)
        {
            return Result.Failure(CreditErrors.CommitExceedsReserved);
        }

        ReservedMinorUnits -= amount;
        CommittedMinorUnits += amount;
        return Result.Success();
    }

    public Result Release(long amount)
    {
        Result valid = ValidateAmount(amount);
        if (valid.IsFailure)
        {
            return valid;
        }

        if (amount > ReservedMinorUnits)
        {
            return Result.Failure(CreditErrors.ReleaseExceedsReserved);
        }

        ReservedMinorUnits -= amount;
        return Result.Success();
    }

    public Result AdjustCommitted(long target)
    {
        if (target < 0 || target + ReservedMinorUnits > LimitMinorUnits)
        {
            return Result.Failure(CreditErrors.AdjustmentInvalid);
        }

        if (target == CommittedMinorUnits)
        {
            return Result.Failure(CreditErrors.AdjustmentUnchanged);
        }

        CommittedMinorUnits = target;
        return Result.Success();
    }

    private static Result ValidateAmount(long amount)
    {
        if (amount <= 0)
        {
            return Result.Failure(CreditErrors.InvalidAmount);
        }

        return Result.Success();
    }
}

public sealed class CreditReservation : Entity
{
    private CreditReservation()
    {
    }

    public Guid Id { get; private set; }
    public Guid AccountId { get; private set; }
    public Guid OrderId { get; private set; }
    public long AmountMinorUnits { get; private set; }
    public CreditReservationStatus Status { get; private set; }

    public CreditAccount Account { get; private set; } = null!;

    public static Result<CreditReservation> Create(Guid accountId, Guid orderId, long amount)
    {
        if (accountId == Guid.Empty || orderId == Guid.Empty || amount <= 0)
        {
            return Result.Failure<CreditReservation>(CreditErrors.IdentifiersRequired);
        }

        return new CreditReservation
        {
            Id = Guid.NewGuid(),
            AccountId = accountId,
            OrderId = orderId,
            AmountMinorUnits = amount,
            Status = CreditReservationStatus.Reserved
        };
    }

    public Result Commit()
    {
        if (Status != CreditReservationStatus.Reserved)
        {
            return Result.Failure(CreditErrors.ReservationNotReserved);
        }

        Status = CreditReservationStatus.Committed;
        return Result.Success();
    }

    public Result Release()
    {
        if (Status != CreditReservationStatus.Reserved)
        {
            return Result.Failure(CreditErrors.ReservationNotReserved);
        }

        Status = CreditReservationStatus.Released;
        return Result.Success();
    }
}

public sealed class CreditLedger
{
    private CreditLedger()
    {
    }

    public Guid Id { get; private set; }
    public Guid CustomerId { get; private set; }
    public Guid? ReservationId { get; private set; }
    public Guid? OrderId { get; private set; }
    public CreditOperationType Operation { get; private set; }
    public long AmountMinorUnits { get; private set; }
    public string IdempotencyKey { get; private set; } = string.Empty;
    public DateTime OccurredAtUtc { get; private set; }
    public long? BalanceAfterMinorUnits { get; private set; }

    public static Result<CreditLedger> Record(
        Guid customerId,
        Guid? reservationId,
        Guid? orderId,
        CreditOperationType operation,
        long amount,
        string idempotencyKey,
        DateTime occurredAtUtc,
        long? balanceAfter)
    {
        if (customerId == Guid.Empty || amount < 0)
        {
            return Result.Failure<CreditLedger>(CreditErrors.InvalidAmount);
        }

        Result<string> key = FinanceText.Required(idempotencyKey, 160, CreditErrors.InvalidIdempotencyKey);
        if (key.IsFailure)
        {
            return Result.Failure<CreditLedger>(key.Error);
        }

        return new CreditLedger
        {
            Id = Guid.NewGuid(),
            CustomerId = customerId,
            ReservationId = reservationId,
            OrderId = orderId,
            Operation = operation,
            AmountMinorUnits = amount,
            IdempotencyKey = key.Value,
            OccurredAtUtc = occurredAtUtc,
            BalanceAfterMinorUnits = balanceAfter
        };
    }
}
