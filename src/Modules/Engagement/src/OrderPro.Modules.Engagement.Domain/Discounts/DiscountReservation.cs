using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.Domain.Discounts;

public static class DiscountReservationErrors
{
    public static readonly Error IdentifiersRequired =
        Error.Problem("DiscountReservations.IdentifiersRequired", "Reservation identifiers are required");

    public static readonly Error InvalidTotals =
        Error.Problem("DiscountReservations.InvalidTotals", "Reservation totals are invalid");

    public static readonly Error InvalidValue =
        Error.Problem("DiscountReservations.InvalidValue", "Required value is invalid");

    public static readonly Error IdempotencyConflict =
        Error.Conflict("DiscountReservations.IdempotencyConflict", "idempotency_conflict");

    public static readonly Error Terminal =
        Error.Problem("DiscountReservations.Terminal", "discount_reservation_terminal");

    public static readonly Error InvalidEntry =
        Error.Problem("DiscountReservations.InvalidEntry", "Reservation entry is invalid");

    public static Error NotFound(Guid reservationId) =>
        Error.NotFound(
            "DiscountReservations.NotFound",
            $"The discount reservation with the identifier {reservationId} was not found");

    public static readonly Error OrderAlreadyReserved =
        Error.Conflict("DiscountReservations.OrderAlreadyReserved", "order_discount_reservation_exists");

    public static readonly Error SchemeChanged =
        Error.Problem("DiscountReservations.SchemeChanged", "discount_changed_during_reservation");

    public static readonly Error ReservedDiscountMissing =
        Error.Problem("DiscountReservations.ReservedDiscountMissing", "reserved_discount_missing");

    public static readonly Error QuoteSnapshotInvalid =
        Error.Problem("DiscountReservations.QuoteSnapshotInvalid", "discount_quote_snapshot_invalid");
}

public sealed class DiscountReservation : Entity
{
    private readonly List<DiscountReservationEntry> _entries = [];

    private DiscountReservation()
    {
    }

    public Guid Id { get; private set; }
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

        return new DiscountReservation
        {
            Id = Guid.NewGuid(),
            OrderId = orderId,
            CustomerId = customerId,
            IdempotencyKey = key.Value,
            RequestFingerprint = requestFingerprint.Value,
            QuoteJson = quote.Value,
            SubtotalMinorUnits = subtotal,
            DiscountMinorUnits = discount,
            TotalMinorUnits = total,
            ExpiresAtUtc = expiresAtUtc,
            CreatedAtUtc = now,
            State = DiscountReservationState.Reserved
        };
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
}

public sealed class DiscountReservationEntry : Entity
{
    private DiscountReservationEntry()
    {
    }

    public Guid Id { get; private set; }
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

        return new DiscountReservationEntry
        {
            Id = Guid.NewGuid(),
            ReservationId = reservationId,
            DiscountId = discountId,
            AmountMinorUnits = amount,
            ReservedQuantity = quantity
        };
    }
}
