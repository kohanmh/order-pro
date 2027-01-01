using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Domain.Carts;

public sealed record CartSavingsLine(
    long ListUnitPriceMinorUnits,
    long ChargedUnitPriceMinorUnits,
    int Quantity,
    IReadOnlyList<long> SchemeDiscounts)
{
    public long GrossMinorUnits => checked(ListUnitPriceMinorUnits * Quantity);

    public long MarkdownMinorUnits => checked((ListUnitPriceMinorUnits - ChargedUnitPriceMinorUnits) * Quantity);

    public long SavingsMinorUnits => checked(Math.Max(0, MarkdownMinorUnits) + SchemeDiscounts.Sum());

    public int SavingsPercent => CartSavings.Percent(SavingsMinorUnits, GrossMinorUnits);
}

public static class CartSavings
{
    public static int Percent(long savingsMinorUnits, long grossMinorUnits) =>
        grossMinorUnits <= 0
            ? 0
            : (int)Math.Round(100m * Math.Max(0, savingsMinorUnits) / grossMinorUnits, 0, MidpointRounding.ToEven);

    public static (long GrossMinorUnits, long SavingsMinorUnits, int SavingsPercent) Summarize(
        IEnumerable<CartSavingsLine> lines)
    {
        CartSavingsLine[] materialized = lines.ToArray();
        long gross = materialized.Sum(x => x.GrossMinorUnits);
        long savings = materialized.Sum(x => x.SavingsMinorUnits);
        return (gross, savings, Percent(savings, gross));
    }
}

public sealed record CartGroupingLine(Guid? VendorId, long UnitPriceMinorUnits, int Quantity);

public sealed record CartGroupingSummary(Guid? VendorId, long TotalMinorUnits, int LineCount);

public static class CartGroupingPolicy
{
    public static IReadOnlyList<CartGroupingSummary> Summarize(IEnumerable<CartGroupingLine> lines) =>
        lines
            .GroupBy(x => x.VendorId)
            .Select(x => new CartGroupingSummary(
                x.Key,
                x.Sum(v => checked(v.UnitPriceMinorUnits * v.Quantity)),
                x.Count()))
            .ToArray();
}

public static class CartQuantityPolicy
{
    public static int? Parse(string? value) =>
        int.TryParse(value, out int quantity) && quantity > 0 ? quantity : null;

    public static string? Error(int quantity, int minimum, int maximum, int packSize)
    {
        if (quantity < minimum)
        {
            return $"حداقل تعداد قابل سفارش {minimum} است";
        }

        if (maximum > 0 && quantity > maximum)
        {
            return $"حداکثر تعداد قابل سفارش {maximum} است";
        }

        if (packSize < 1 || quantity % packSize != 0)
        {
            return $"تعداد باید مضربی از {packSize} باشد";
        }

        if (minimum < 1 || maximum < 0)
        {
            return null;
        }

        OrderQuantityDecision decision = OrderQuantityMath.Evaluate(
            minimum,
            offerMinimum: null,
            maximum,
            offerMaximum: null,
            packSize,
            quantity,
            currentQuantity: 0,
            OrderQuantityOperation.Replace,
            OrderMinimumCombination.OfferWhenPresent);
        return decision.IsValid ? null : $"تعداد باید مضربی از {packSize} باشد";
    }

    public static bool IsValidationError(string? message) =>
        message is "order_quantity_invalid"
        || message?.StartsWith("حداقل تعداد قابل سفارش ", StringComparison.Ordinal) == true
        || message?.StartsWith("حداکثر تعداد قابل سفارش ", StringComparison.Ordinal) == true
        || message?.StartsWith("تعداد باید مضربی از ", StringComparison.Ordinal) == true;
}
