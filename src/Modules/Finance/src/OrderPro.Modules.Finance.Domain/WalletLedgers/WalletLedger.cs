
using OrderPro.Modules.Finance.Domain;
using OrderPro.Modules.Finance.Domain.Wallets;
using OrderPro.Modules.Finance.Domain.WalletTransactions;
namespace OrderPro.Modules.Finance.Domain.WalletLedgers;

public sealed class WalletLedger : AggregateRoot
{
    private WalletLedger()
    {
    }

    private WalletLedger(
        Guid id,
        Guid customerId,
        Guid orderId,
        WalletOperationType operation,
        long amountMinorUnits,
        string idempotencyKey,
        DateTime occurredAtUtc)
        : base(id)
    {
        CustomerId = customerId;
        OrderId = orderId;
        Operation = operation;
        AmountMinorUnits = amountMinorUnits;
        IdempotencyKey = idempotencyKey;
        OccurredAtUtc = occurredAtUtc;
    }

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

        return new WalletLedger(
            Guid.NewGuid(),
            customerId,
            orderId,
            operation,
            amount,
            key.Value,
            occurredAtUtc);
    }
}
