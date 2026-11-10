using OrderPro.BuildingBlocks.Domain;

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
        TaxInclusiveBreakdown prices = TaxInclusiveMoney.Compute(listedPrice, taxPercent, discountPercent);
        return new CartDisplayPrices(prices.Gross, prices.Net, prices.DiscountedNet, prices.Final);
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
        decimal unit = listedUnitPrice < 0 ? 0m : listedUnitPrice;
        TaxInclusiveBreakdown prices = TaxInclusiveMoney.FromAbsoluteDiscount(
            unit * qty,
            taxPercent,
            lineDiscountAmount);
        return new CartDisplayPrices(prices.Gross, prices.Net, prices.DiscountedNet, prices.Final);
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
}
