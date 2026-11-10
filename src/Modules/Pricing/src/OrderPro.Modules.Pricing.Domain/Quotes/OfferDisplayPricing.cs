using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Pricing.Domain.Quotes;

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
        decimal tax = taxPercent > 0 ? taxPercent : 0m;
        decimal discount = discountPercent < 0 ? 0m : Math.Min(100m, discountPercent);
        decimal price = listedPrice < 0 ? 0m : listedPrice;
        decimal basePrice = NetFromGross(price, tax);
        decimal discountPrice;
        decimal finalPrice;
        if (discount == 0m)
        {
            discountPrice = basePrice;
            finalPrice = price;
        }
        else
        {
            discountPrice = decimal.Round(
                basePrice - discount * basePrice / 100m,
                2,
                MidpointRounding.AwayFromZero);
            if (discountPrice < 0m)
            {
                discountPrice = 0m;
            }

            finalPrice = discountPrice + LineTax(discountPrice, tax);
        }

        decimal current = CurrentMarginPercent(price, finalPrice);
        decimal max = MaxMarginPercent(
            schemeMaxMarginPercent > 0 ? schemeMaxMarginPercent : discount,
            current);
        return new OfferDisplayPrices(price, basePrice, discountPrice, finalPrice, max, current);
    }

    private static decimal NetFromGross(decimal grossAmount, decimal percent)
    {
        if (grossAmount <= 0 || percent <= 0)
        {
            return grossAmount < 0 ? 0m : grossAmount;
        }

        return decimal.Round(grossAmount * 100m / (100m + percent), 2, MidpointRounding.AwayFromZero);
    }

    private static decimal LineTax(decimal taxableAmount, decimal percent)
    {
        if (taxableAmount <= 0 || percent <= 0)
        {
            return 0m;
        }

        return decimal.Round(taxableAmount * percent / 100m, 2, MidpointRounding.AwayFromZero);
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
