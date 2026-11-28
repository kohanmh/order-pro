
namespace OrderPro.Modules.Finance.Domain.CreditAccounts;

public sealed class CreditAccount : Entity
{
    private CreditAccount()
    {
    }

    private CreditAccount(Guid id, Guid customerId, long limitMinorUnits)
        : base(id)
    {
        CustomerId = customerId;
        LimitMinorUnits = limitMinorUnits;
    }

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

        return new CreditAccount(Guid.NewGuid(), customerId, limitMinorUnits);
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
