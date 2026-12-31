using OrderPro.Modules.Finance.Domain.CreditAccounts;
namespace OrderPro.Modules.Finance.Domain.CreditReservations;

public sealed class CreditReservation : Entity<Guid>
{
    private CreditReservation()
    {
    }

    private CreditReservation(Guid id, Guid accountId, Guid orderId, long amountMinorUnits)
        : base(id)
    {
        AccountId = accountId;
        OrderId = orderId;
        AmountMinorUnits = amountMinorUnits;
        Status = CreditReservationStatus.Reserved;
    }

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

        return new CreditReservation(Guid.NewGuid(), accountId, orderId, amount);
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
