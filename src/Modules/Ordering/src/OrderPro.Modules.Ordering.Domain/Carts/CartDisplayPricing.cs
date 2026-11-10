namespace OrderPro.Modules.Ordering.Domain.Carts;

public sealed record CartDisplayPrices(decimal Price, decimal BasePrice, decimal DiscountPrice, decimal FinalPrice);

public static class CartDisplayPricing
{
    /// <summary>
    /// Unit-level display (qty = 1). Prefer <see cref="ComputeLine"/> for cart lines so
    /// tax-inclusive strip and absolute discount ceilings match checkout settlement.
    /// </summary>
    public static CartDisplayPrices Compute(decimal listedPrice, decimal taxPercent, decimal discountPercent)
    {
        decimal lineDiscount = 0m;
        if (discountPercent > 0)
        {
            long unitGross = ToMinorUnits(listedPrice);
            long baseNet = TaxInclusivePricing.NetMinorUnits(unitGross, taxPercent > 0 ? taxPercent : 0m);
            decimal percent = Math.Min(100m, discountPercent);
            lineDiscount = decimal.Round(baseNet * percent / 100m, 0, MidpointRounding.AwayFromZero);
        }

        return ToUnit(ComputeLine(listedPrice, 1, taxPercent, lineDiscount), 1);
    }

    /// <summary>
    /// Line totals using the same settlement math as checkout / order / invoice:
    /// strip tax from the listed unit at 0dp, × qty, subtract exclusive discount, re-tax at 0dp.
    /// </summary>
    public static CartDisplayPrices ComputeLine(
        decimal listedUnitPrice,
        int quantity,
        decimal taxPercent,
        decimal lineDiscountAmount)
    {
        int qty = quantity > 0 ? quantity : 1;
        decimal tax = taxPercent > 0 ? taxPercent : 0m;
        long unitGross = ToMinorUnits(listedUnitPrice);
        long lineGross = checked(unitGross * qty);
        long unitNet = TaxInclusivePricing.NetMinorUnits(unitGross, tax);
        long lineBase = checked(unitNet * qty);
        long discount = ToMinorUnits(lineDiscountAmount < 0 ? 0m : lineDiscountAmount);
        if (discount > lineBase)
        {
            discount = lineBase;
        }

        long taxAmount = LineTax(lineBase, discount, tax);
        long afterDiscount = checked(lineBase - discount);
        long final = checked(afterDiscount + taxAmount);
        return new CartDisplayPrices(lineGross, lineBase, afterDiscount, final);
    }

    public static CartDisplayPrices ToUnit(CartDisplayPrices line, int quantity)
    {
        int qty = quantity > 0 ? quantity : 1;
        return new CartDisplayPrices(
            decimal.Round(line.Price / qty, 2, MidpointRounding.AwayFromZero),
            decimal.Round(line.BasePrice / qty, 2, MidpointRounding.AwayFromZero),
            decimal.Round(line.DiscountPrice / qty, 2, MidpointRounding.AwayFromZero),
            decimal.Round(line.FinalPrice / qty, 2, MidpointRounding.AwayFromZero));
    }

    private static long ToMinorUnits(decimal amount) =>
        (long)decimal.Round(amount < 0 ? 0m : amount, 0, MidpointRounding.AwayFromZero);

    /// <summary>
    /// Same formula as checkout tax calculator for valid inputs (0dp AwayFromZero).
    /// </summary>
    private static long LineTax(long subtotalMinorUnits, long discountMinorUnits, decimal taxPercent)
    {
        if (subtotalMinorUnits <= 0 || taxPercent <= 0 || discountMinorUnits < 0 || discountMinorUnits > subtotalMinorUnits)
        {
            return 0L;
        }

        return (long)decimal.Round(
            (subtotalMinorUnits - discountMinorUnits) * taxPercent / 100m,
            0,
            MidpointRounding.AwayFromZero);
    }
}
