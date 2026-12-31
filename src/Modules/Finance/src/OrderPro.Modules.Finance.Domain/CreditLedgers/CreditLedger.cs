using OrderPro.Modules.Finance.Domain.CreditAccounts;
namespace OrderPro.Modules.Finance.Domain.CreditLedgers;

public sealed class CreditLedger : Entity<Guid>
{
    private CreditLedger()
    {
    }
    private CreditLedger(
        Guid id,
        Guid customerId,
        Guid? reservationId,
        Guid? orderId,
        CreditOperationType operation,
        long amountMinorUnits,
        string idempotencyKey,
        DateTime occurredAtUtc,
        long? balanceAfterMinorUnits) : base(id)
    {
        CustomerId = customerId;
        ReservationId = reservationId;
        OrderId = orderId;
        Operation = operation;
        AmountMinorUnits = amountMinorUnits;
        IdempotencyKey = idempotencyKey;
        OccurredAtUtc = occurredAtUtc;
        BalanceAfterMinorUnits = balanceAfterMinorUnits;
    }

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

        return new CreditLedger(
            Guid.NewGuid(),
            customerId,
            reservationId,
            orderId,
            operation,
            amount,
            key.Value,
            occurredAtUtc,
            balanceAfter);

    }
}
