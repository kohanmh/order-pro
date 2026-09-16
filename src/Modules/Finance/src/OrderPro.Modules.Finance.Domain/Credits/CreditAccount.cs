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
