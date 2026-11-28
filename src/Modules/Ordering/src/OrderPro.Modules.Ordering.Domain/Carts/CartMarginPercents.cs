

namespace OrderPro.Modules.Ordering.Domain.Carts;

public static class CartMarginPercents
{
    public static decimal Current(decimal listedUnitPrice, decimal finalUnitPrice)
    {
        if (listedUnitPrice <= 0m || finalUnitPrice < 0m || finalUnitPrice >= listedUnitPrice)
        {
            return 0m;
        }

        return decimal.Round(
            (listedUnitPrice - finalUnitPrice) * 100m / listedUnitPrice,
            0,
            MidpointRounding.AwayFromZero);
    }

    public static decimal Max(decimal schemeMaxPercent, decimal currentPercent) =>
        decimal.Round(
            Math.Max(0m, Math.Max(schemeMaxPercent, currentPercent)),
            2,
            MidpointRounding.AwayFromZero);
}
