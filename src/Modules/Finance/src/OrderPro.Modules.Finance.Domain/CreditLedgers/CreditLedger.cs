
using OrderPro.Modules.Finance.Domain;
using OrderPro.Modules.Finance.Domain.CreditAccounts;
namespace OrderPro.Modules.Finance.Domain.CreditLedgers;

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
