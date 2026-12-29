
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Pricing.Domain.OfferDisplayPricings;

/// <summary>
/// Storefront breakdown for a listed (tax-inclusive) unit price.
/// Same contract as Catalog/Ordering: price → base → discount → final + margins.
/// </summary>
public sealed record OfferDisplayPrices(
    decimal Price,
    decimal BasePrice,
    decimal DiscountPrice,
    decimal FinalPrice,
    decimal MaxMarginPercent,
    decimal CurrentMarginPercent);

/// <summary>
/// Same formula as Catalog <c>ProductDisplayPricing</c>:
/// tax-inclusive list → exclusive net (2dp) → discount on net (2dp) → add tax (2dp).
/// Zero discount keeps final equal to listed (no strip/re-tax drift).
/// </summary>
public static class OfferDisplayPricing
{
    public static OfferDisplayPrices Compute(
        decimal listedPrice,
        decimal taxPercent,
        decimal discountPercent,
        decimal schemeMaxMarginPercent = 0m)
    {
        CommercialDisplayPrices display = CommercialMoney.DisplayUnit(listedPrice, taxPercent, discountPercent);
        decimal price = display.Price;
        decimal basePrice = display.BasePrice;
        decimal discountPrice = display.DiscountPrice;
        decimal finalPrice = display.FinalPrice;
        decimal discount = discountPercent < 0 ? 0m : Math.Min(100m, discountPercent);

        decimal current = CurrentMarginPercent(price, finalPrice);
        decimal max = MaxMarginPercent(
            schemeMaxMarginPercent > 0 ? schemeMaxMarginPercent : discount,
            current);
        return new OfferDisplayPrices(price, basePrice, discountPrice, finalPrice, max, current);
    }

    public static decimal CurrentMarginPercent(decimal listedPrice, decimal finalPrice)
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

    public static decimal MaxMarginPercent(decimal schemeMaxPercent, decimal currentPercent) =>
        decimal.Round(
            Math.Max(0m, Math.Max(schemeMaxPercent, currentPercent)),
            2,
            MidpointRounding.AwayFromZero);
}
