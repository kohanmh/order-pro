
using OrderPro.Modules.Engagement.Domain;
using OrderPro.Modules.Engagement.Domain.DiscountReservations.DiscountReservationEntries;
using OrderPro.Modules.Engagement.Domain.Discounts;
namespace OrderPro.Modules.Engagement.Domain.DiscountReservations;

public sealed class DiscountReservation : AggregateRoot<Guid>
{
    private readonly List<DiscountReservationEntry> _entries = [];

    private DiscountReservation()
    {
    }

    private DiscountReservation(
        Guid id,
        Guid orderId,
        Guid? customerId,
        string idempotencyKey,
        string fingerprint,
        string quoteJson,
        long subtotal,
        long discount,
        long total,
        DateTime expiresAtUtc,
        DateTime now)
        : base(id)
    {
        OrderId = orderId;
        CustomerId = customerId;
        IdempotencyKey = idempotencyKey;
        RequestFingerprint = fingerprint;
        QuoteJson = quoteJson;
        SubtotalMinorUnits = subtotal;
        DiscountMinorUnits = discount;
        TotalMinorUnits = total;
        ExpiresAtUtc = expiresAtUtc;
        CreatedAtUtc = now;
        State = DiscountReservationState.Reserved;
    }

    public Guid OrderId { get; private set; }
    public Guid? CustomerId { get; private set; }
    public string IdempotencyKey { get; private set; } = null!;
    public string RequestFingerprint { get; private set; } = null!;
    public string QuoteJson { get; private set; } = null!;
    public long SubtotalMinorUnits { get; private set; }
    public long DiscountMinorUnits { get; private set; }
    public long TotalMinorUnits { get; private set; }
    public DiscountReservationState State { get; private set; }
    public DateTime ExpiresAtUtc { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? CompletedAtUtc { get; private set; }
    public string? TransitionIdempotencyKey { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public IReadOnlyCollection<DiscountReservationEntry> Entries => _entries.AsReadOnly();

    public static Result<DiscountReservation> Create(
        Guid orderId,
        Guid? customerId,
        string idempotencyKey,
        string fingerprint,
        string quoteJson,
        long subtotal,
        long discount,
        long total,
        DateTime expiresAtUtc,
        DateTime now)
    {
        if (orderId == Guid.Empty)
        {
            return Result.Failure<DiscountReservation>(DiscountReservationErrors.IdentifiersRequired);
        }

        if (subtotal < 0 || discount < 0 || total < 0 || discount > subtotal || total != subtotal - discount)
        {
            return Result.Failure<DiscountReservation>(DiscountReservationErrors.InvalidTotals);
        }

        Result<string> key = EngagementText.Required(idempotencyKey, 160, DiscountReservationErrors.InvalidValue);
        if (key.IsFailure)
        {
            return Result.Failure<DiscountReservation>(key.Error);
        }

        Result<string> requestFingerprint = EngagementText.Required(fingerprint, 64, DiscountReservationErrors.InvalidValue);
        if (requestFingerprint.IsFailure)
        {
            return Result.Failure<DiscountReservation>(requestFingerprint.Error);
        }

        Result<string> quote = EngagementText.Required(quoteJson, 64000, DiscountReservationErrors.InvalidValue);
        if (quote.IsFailure)
        {
            return Result.Failure<DiscountReservation>(quote.Error);
        }

        return new DiscountReservation(
            Guid.NewGuid(),
            orderId,
            customerId,
            key.Value,
            requestFingerprint.Value,
            quote.Value,
            subtotal,
            discount,
            total,
            expiresAtUtc,
            now);
    }

    public Result<bool> Transition(bool commit, string idempotencyKey, DateTime now)
    {
        Result<string> key = EngagementText.Required(idempotencyKey, 160, DiscountReservationErrors.InvalidValue);
        if (key.IsFailure)
        {
            return Result.Failure<bool>(key.Error);
        }

        DiscountReservationState target = commit
            ? DiscountReservationState.Committed
            : DiscountReservationState.Released;

        if (State == target)
        {
            if (!string.Equals(TransitionIdempotencyKey, key.Value, StringComparison.Ordinal))
            {
                return Result.Failure<bool>(DiscountReservationErrors.IdempotencyConflict);
            }

            return false;
        }

        if (State != DiscountReservationState.Reserved)
        {
            return Result.Failure<bool>(DiscountReservationErrors.Terminal);
        }

        State = target;
        TransitionIdempotencyKey = key.Value;
        CompletedAtUtc = now;
        return true;
    }

    public Result Reactivate(
        string fingerprint,
        string quoteJson,
        long subtotal,
        long discount,
        long total,
        DateTime expiresAtUtc,
        DateTime now)
    {
        if (State != DiscountReservationState.Released)
        {
            return Result.Failure(DiscountReservationErrors.Terminal);
        }

        if (!string.Equals(RequestFingerprint, fingerprint, StringComparison.Ordinal))
        {
            return Result.Failure(DiscountReservationErrors.IdempotencyConflict);
        }

        if (subtotal < 0 || discount < 0 || total < 0 || discount > subtotal || total != subtotal - discount)
        {
            return Result.Failure(DiscountReservationErrors.InvalidTotals);
        }

        Result<string> quote = EngagementText.Required(quoteJson, 64000, DiscountReservationErrors.InvalidValue);
        if (quote.IsFailure)
        {
            return Result.Failure(quote.Error);
        }

        QuoteJson = quote.Value;
        SubtotalMinorUnits = subtotal;
        DiscountMinorUnits = discount;
        TotalMinorUnits = total;
        ExpiresAtUtc = expiresAtUtc;
        CreatedAtUtc = now;
        CompletedAtUtc = null;
        TransitionIdempotencyKey = null;
        State = DiscountReservationState.Reserved;
        return Result.Success();
    }
}
