
using OrderPro.Modules.Engagement.Domain.DiscountReservations;
using OrderPro.Modules.Engagement.Domain.Discounts;
namespace OrderPro.Modules.Engagement.Domain.DiscountReservations.DiscountReservationEntries;

public sealed class DiscountReservationEntry : Entity<Guid>
{
    private DiscountReservationEntry()
    {
    }

    private DiscountReservationEntry(
        Guid id,
        Guid reservationId,
        Guid discountId,
        long amount,
        int quantity)
        : base(id)
    {
        ReservationId = reservationId;
        DiscountId = discountId;
        AmountMinorUnits = amount;
        ReservedQuantity = quantity;
    }

    public Guid ReservationId { get; private set; }
    public Guid DiscountId { get; private set; }
    public long AmountMinorUnits { get; private set; }
    public int ReservedQuantity { get; private set; }

    public DiscountReservation Reservation { get; private set; } = null!;
    public Discount Discount { get; private set; } = null!;

    public static Result<DiscountReservationEntry> Create(
        Guid reservationId,
        Guid discountId,
        long amount,
        int quantity)
    {
        if (amount <= 0 || quantity < 0)
        {
            return Result.Failure<DiscountReservationEntry>(DiscountReservationErrors.InvalidEntry);
        }

        return new DiscountReservationEntry(
            Guid.NewGuid(),
            reservationId,
            discountId,
            amount,
            quantity);
    }
}
