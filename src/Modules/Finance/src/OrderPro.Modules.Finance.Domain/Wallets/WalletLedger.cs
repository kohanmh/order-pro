using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Finance.Domain.Wallets;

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
