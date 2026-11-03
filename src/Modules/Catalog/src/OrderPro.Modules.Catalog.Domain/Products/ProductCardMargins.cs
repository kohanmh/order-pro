namespace OrderPro.Modules.Catalog.Domain.Products;

/// <summary>
/// Storefront margin badges. List price is vendor list when active, else catalog.
/// currentMarginPercent = (listPrice - finalPrice) / listPrice × 100.
/// maxMarginPercent = scheme ceiling (at least current).
/// </summary>
public static class ProductCardMargins
{
    public static decimal CurrentPercent(decimal listedPrice, decimal finalPrice)
    {
        if (listedPrice <= 0m || finalPrice < 0m || finalPrice >= listedPrice)
        {
            return 0m;
        }

        return decimal.Round(
            (listedPrice - finalPrice) * 100m / listedPrice,
            0,
            MidpointRounding.AwayFromZero);
    }

    public static decimal MaxPercent(decimal schemeMaxPercent, decimal currentPercent) =>
        decimal.Round(
            Math.Max(0m, Math.Max(schemeMaxPercent, currentPercent)),
            2,
            MidpointRounding.AwayFromZero);
}
