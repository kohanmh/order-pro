using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Domain.Checkout;

public static class CheckoutErrors
{
    public static readonly Error InvalidTaxInputs =
        Error.Problem("Checkout.InvalidTaxInputs", "Tax inputs are outside their valid range");

    public static readonly Error PreflightIncomplete =
        Error.Problem("Checkout.PreflightIncomplete", "checkout_preflight_incomplete");

    public static readonly Error InvalidHistoricalBasket =
        Error.Problem("Checkout.InvalidHistoricalBasket", "Historical basket lines must have a product and positive quantity");
}

public sealed record CheckoutTaxLineInput(
    Guid LineId,
    long SubtotalMinorUnits,
    long DiscountMinorUnits,
    decimal TaxPercent);

public sealed record CheckoutTaxLineSnapshot(
    Guid LineId,
    long SubtotalMinorUnits,
    long DiscountMinorUnits,
    decimal TaxPercent,
    long TaxMinorUnits,
    long TotalMinorUnits);

public static class CheckoutTaxCalculator
{
    public static Result<IReadOnlyList<CheckoutTaxLineSnapshot>> CalculateLines(
        IEnumerable<CheckoutTaxLineInput> source)
    {
        var snapshots = new List<CheckoutTaxLineSnapshot>();
        foreach (CheckoutTaxLineInput line in source)
        {
            Result<long> tax = Calculate(line.SubtotalMinorUnits, line.DiscountMinorUnits, line.TaxPercent);
            if (tax.IsFailure)
            {
                return Result.Failure<IReadOnlyList<CheckoutTaxLineSnapshot>>(tax.Error);
            }

            snapshots.Add(new CheckoutTaxLineSnapshot(
                line.LineId,
                line.SubtotalMinorUnits,
                line.DiscountMinorUnits,
                line.TaxPercent,
                tax.Value,
                checked(line.SubtotalMinorUnits - line.DiscountMinorUnits + tax.Value)));
        }

        return snapshots;
    }

    public static Result<long> Calculate(long subtotalMinorUnits, long discountMinorUnits, decimal taxPercent)
    {
        if (discountMinorUnits < 0 || taxPercent is < 0 or > 100)
        {
            return Result.Failure<long>(CheckoutErrors.InvalidTaxInputs);
        }

        if (subtotalMinorUnits <= 0 || taxPercent == 0)
        {
            return 0L;
        }

        if (discountMinorUnits > subtotalMinorUnits)
        {
            return Result.Failure<long>(CheckoutErrors.InvalidTaxInputs);
        }

        return checked((long)decimal.Round(
            (subtotalMinorUnits - discountMinorUnits) * taxPercent / 100m,
            0,
            MidpointRounding.AwayFromZero));
    }
}

public static class CheckoutPreflightPolicy
{
    public static Result<IReadOnlyDictionary<TKey, TValue>> IndexComplete<TKey, TValue>(
        IEnumerable<TKey> expectedKeys,
        IEnumerable<TValue> resolved,
        Func<TValue, TKey> keySelector)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(expectedKeys);
        ArgumentNullException.ThrowIfNull(resolved);
        ArgumentNullException.ThrowIfNull(keySelector);

        TKey[] expected = expectedKeys.ToArray();
        TValue[] values = resolved.ToArray();
        Dictionary<TKey, TValue> map;
        try
        {
            map = values.ToDictionary(keySelector);
        }
        catch (ArgumentException)
        {
            return Result.Failure<IReadOnlyDictionary<TKey, TValue>>(CheckoutErrors.PreflightIncomplete);
        }

        if (expected.Length != values.Length
            || expected.Distinct().Count() != expected.Length
            || expected.Any(x => !map.ContainsKey(x)))
        {
            return Result.Failure<IReadOnlyDictionary<TKey, TValue>>(CheckoutErrors.PreflightIncomplete);
        }

        return map;
    }
}

public static class CheckoutDeliverySnapshotPolicy
{
    public static string Capture(string? address) => address?.Trim() ?? string.Empty;
}

public static class OrderAudienceScopePolicy
{
    public static bool CanRead(
        Guid orderCustomerId,
        Guid? orderStoreId,
        Guid activeCustomerId,
        IReadOnlySet<Guid> assignedStoreIds,
        bool isApprover)
    {
        if (orderCustomerId != activeCustomerId)
        {
            return false;
        }

        return isApprover || orderStoreId.HasValue && assignedStoreIds.Contains(orderStoreId.Value);
    }
}

public sealed record HistoricalOrderLine(Guid ProductId, int Quantity, DateOnly? Occasion, Guid? OccasionId = null);

public sealed record TypicalBasketLine(Guid ProductId, int Quantity, int SeenIn, int OccasionCount);

public static class TypicalBasketCalculator
{
    public static Result<IReadOnlyList<TypicalBasketLine>> Calculate(
        IEnumerable<HistoricalOrderLine> source,
        decimal minOrderShare = 0.5m)
    {
        HistoricalOrderLine[] lines = source.ToArray();
        if (lines.Length == 0)
        {
            return Array.Empty<TypicalBasketLine>();
        }

        if (minOrderShare <= 0 || minOrderShare > 1 || lines.Any(x => x.ProductId == Guid.Empty || x.Quantity <= 0))
        {
            return Result.Failure<IReadOnlyList<TypicalBasketLine>>(CheckoutErrors.InvalidHistoricalBasket);
        }

        var scoped = lines
            .Select((line, index) => new { Line = line, Occasion = OccasionKey(line, index) })
            .ToArray();

        int occasionCount = scoped.Select(x => x.Occasion).Distinct(StringComparer.Ordinal).Count();
        int threshold = Math.Max(1, (int)Math.Ceiling(occasionCount * minOrderShare));
        TypicalBasketLine[] result = scoped
            .GroupBy(x => x.Line.ProductId)
            .Select(group => new
            {
                ProductId = group.Key,
                Quantities = group.GroupBy(x => x.Occasion).Select(day => day.Sum(x => x.Line.Quantity)).Order().ToArray()
            })
            .Where(x => x.Quantities.Length >= threshold)
            .Select(x => new TypicalBasketLine(x.ProductId, Median(x.Quantities), x.Quantities.Length, occasionCount))
            .OrderByDescending(x => x.SeenIn)
            .ThenByDescending(x => x.Quantity)
            .ThenBy(x => x.ProductId)
            .ToArray();

        return result;
    }

    private static string OccasionKey(HistoricalOrderLine line, int index)
    {
        if (line.Occasion.HasValue)
        {
            return $"d:{line.Occasion:yyyyMMdd}";
        }

        if (line.OccasionId.HasValue)
        {
            return $"i:{line.OccasionId:N}";
        }

        return $"missing:{index}";
    }

    private static int Median(int[] sorted)
    {
        int middle = sorted.Length / 2;
        return sorted.Length % 2 == 1
            ? sorted[middle]
            : checked((int)Math.Round((sorted[middle - 1] + sorted[middle]) / 2m, MidpointRounding.ToEven));
    }
}
