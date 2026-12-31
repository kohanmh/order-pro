using OrderPro.Modules.Finance.Domain.WalletTopUpRequests;

namespace OrderPro.Modules.Finance.Domain.WalletTransactions;

public sealed class WalletTransaction : AggregateRoot<Guid>
{
    private WalletTransaction()
    {
    }

    private WalletTransaction(
        Guid id,
        Guid walletId,
        Guid customerId,
        WalletOperationType transactionType,
        long amountMinorUnits,
        long balanceAfterMinorUnits,
        Guid? orderId,
        Guid? topUpRequestId,
        string description,
        Guid? createdBy,
        DateTime createdAtUtc)
        : base(id)
    {
        WalletId = walletId;
        CustomerId = customerId;
        TransactionType = transactionType;
        AmountMinorUnits = amountMinorUnits;
        BalanceAfterMinorUnits = balanceAfterMinorUnits;
        OrderId = orderId;
        TopUpRequestId = topUpRequestId;
        Description = description;
        CreatedBy = createdBy;
        CreatedAtUtc = createdAtUtc;
    }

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

        return new WalletTransaction(
            Guid.NewGuid(),
            walletId,
            customerId,
            type,
            amount,
            balance,
            orderId,
            topUpRequestId,
            (description ?? string.Empty).Trim(),
            actorId,
            now);
    }
}
