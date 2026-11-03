namespace OrderPro.Modules.Ordering.Domain.Carts;

public sealed record CartDisplayPrices(decimal Price, decimal BasePrice, decimal DiscountPrice, decimal FinalPrice);

public static class CartDisplayPricing
{
    /// <summary>
    /// Unit-level display (qty = 1). Prefer <see cref="ComputeLine"/> for cart lines so
    /// tax-inclusive strip and absolute discount ceilings match checkout / Excel.
    /// </summary>
    public static CartDisplayPrices Compute(decimal listedPrice, decimal taxPercent, decimal discountPercent)
    {
        decimal lineDiscount = 0m;
        if (discountPercent > 0)
        {
            decimal tax = taxPercent > 0 ? taxPercent : 0m;
            decimal price = listedPrice < 0 ? 0m : listedPrice;
            decimal basePrice = NetFromGross(price, tax);
            decimal percent = Math.Min(100m, discountPercent);
            lineDiscount = decimal.Round(basePrice * percent / 100m, 2, MidpointRounding.AwayFromZero);
        }

        return ToUnit(ComputeLine(listedPrice, 1, taxPercent, lineDiscount), 1);
    }

    /// <summary>
    /// Line totals: strip tax from gross line, subtract absolute exclusive discount, re-apply tax.
    /// Matches spreadsheet / checkout when list prices are tax-inclusive.
    /// </summary>
    public static CartDisplayPrices ComputeLine(
        decimal listedUnitPrice,
        int quantity,
        decimal taxPercent,
        decimal lineDiscountAmount)
    {
        int qty = quantity > 0 ? quantity : 1;
        decimal tax = taxPercent > 0 ? taxPercent : 0m;
        decimal unit = listedUnitPrice < 0 ? 0m : listedUnitPrice;
        decimal lineGross = unit * qty;
        decimal lineBase = NetFromGross(lineGross, tax);
        decimal discount = lineDiscountAmount < 0 ? 0m : Math.Min(lineDiscountAmount, lineBase);
        decimal lineAfter = decimal.Round(lineBase - discount, 2, MidpointRounding.AwayFromZero);
        if (lineAfter < 0m)
        {
            lineAfter = 0m;
        }

        decimal lineTax = lineAfter <= 0m || tax <= 0m
            ? 0m
            : decimal.Round(lineAfter * tax / 100m, 2, MidpointRounding.AwayFromZero);
        return new CartDisplayPrices(lineGross, lineBase, lineAfter, lineAfter + lineTax);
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

    private static decimal NetFromGross(decimal gross, decimal taxPercent) =>
        taxPercent <= 0
            ? gross
            : decimal.Round(gross * 100m / (100m + taxPercent), 2, MidpointRounding.AwayFromZero);
}
