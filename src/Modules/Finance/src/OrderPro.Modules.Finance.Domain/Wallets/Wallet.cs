using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Finance.Domain.Wallets;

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
