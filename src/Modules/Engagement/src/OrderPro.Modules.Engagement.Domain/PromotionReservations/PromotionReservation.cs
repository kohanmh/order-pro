
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Promotions;
namespace OrderPro.Modules.Engagement.Domain.PromotionReservations;

public sealed class PromotionReservation : Entity<Guid>
{
    // Existing business ledger capacity is deliberately unchanged.
    public const int MaxLedgerKeyLength = 120;

    private PromotionReservation()
    {
    }

    private PromotionReservation(
        Guid id,
        Guid promotionId,
        string key,
        string fingerprint,
        decimal amount,
        DateTime now,
        Guid? orderId,
        Guid? customerId)
        : base(id)
    {
        PromotionId = promotionId;
        IdempotencyKey = key.Trim();
        RequestFingerprint = fingerprint;
        Amount = amount;
        OrderId = orderId;
        CustomerId = customerId;
        State = ReservationState.Reserved;
        CreatedAtUtc = now;
        UpdatedAtUtc = now;
    }

    public Guid PromotionId { get; private set; }
    public string IdempotencyKey { get; private set; } = null!;
    public string RequestFingerprint { get; private set; } = null!;
    public decimal Amount { get; private set; }
    public ReservationState State { get; private set; }
    public Guid? OrderId { get; private set; }
    public Guid? CustomerId { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public Promotion Promotion { get; private set; } = null!;

    public static Result<PromotionReservation> Create(
        Guid promotionId,
        string key,
        string fingerprint,
        decimal amount,
        DateTime now,
        Guid? orderId = null,
        Guid? customerId = null)
    {
        if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(fingerprint))
        {
            return Result.Failure<PromotionReservation>(PromotionErrors.IdempotencyRequired);
        }

        if (orderId.HasValue != customerId.HasValue)
        {
            return Result.Failure<PromotionReservation>(PromotionErrors.AttributionMismatch);
        }

        return new PromotionReservation(
            Guid.NewGuid(),
            promotionId,
            key,
            fingerprint,
            amount,
            now,
            orderId,
            customerId);
    }

    public Result Commit(DateTime now)
    {
        if (State == ReservationState.Committed)
        {
            return Result.Success();
        }

        if (State != ReservationState.Reserved)
        {
            return Result.Failure(PromotionErrors.CannotCommitReleased);
        }

        State = ReservationState.Committed;
        UpdatedAtUtc = now;
        return Result.Success();
    }

    public Result Release(DateTime now)
    {
        if (State == ReservationState.Released)
        {
            return Result.Success();
        }

        if (State != ReservationState.Reserved)
        {
            return Result.Failure(PromotionErrors.CannotReleaseCommitted);
        }

        State = ReservationState.Released;
        UpdatedAtUtc = now;
        return Result.Success();
    }
}
