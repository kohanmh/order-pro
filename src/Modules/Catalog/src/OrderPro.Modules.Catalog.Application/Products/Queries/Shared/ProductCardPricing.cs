
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Domain.TaxRates;
namespace OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

internal static class ProductCardPricing
{
    public static ProductCardResponse WithListedPrice(
        ProductCardResponse card,
        decimal listedPrice,
        decimal discountPercent = 0m,
        Guid? listedVendorId = null,
        decimal maxMarginPercent = 0m,
        Guid? listedVendorBranchId = null,
        Guid? listedVendorProductId = null,
        Guid? listedPriceId = null,
        DateTime? listedPriceValidFromUtc = null,
        DateTime? listedPriceValidUntilUtc = null)
    {
        ProductDisplayPrices prices = ProductDisplayPricing.Compute(listedPrice, card.TaxPercent, discountPercent);
        ProductCardResponse priced = ApplyPrices(
            card,
            prices,
            listedVendorId,
            discountPercent,
            maxMarginPercent > 0 ? maxMarginPercent : discountPercent,
            listedVendorBranchId,
            listedVendorProductId,
            listedPriceId);

        return priced with
        {
            ListedPriceValidFromUtc = listedPriceValidFromUtc ?? card.ListedPriceValidFromUtc,
            ListedPriceValidUntilUtc = listedPriceValidFromUtc.HasValue
                ? listedPriceValidUntilUtc
                : card.ListedPriceValidUntilUtc
        };
    }

    /// <summary>
    /// Positive tax uses the listed gross and the discount percent:
    /// strip tax, discount the exact net, add tax, round once.
    /// A capped preview with no percent is turned back into that percent
    /// from the exact net so the payable is not the integer net plus a second tax round.
    /// Applies Engagement preview while keeping Catalog finalPrice aligned with Pricing.
    /// Primary path recomputes from <paramref name="discountPercent"/> (same as
    /// <c>OfferDisplayPricing</c>). Absolute Engagement net is used only when it is a
    /// real ceiling below the percent-derived exclusive price — never when integer-rial
    /// rounding inflated the net above the 2dp exclusive base (that caused +0.06 drift).
    /// </summary>
    public static ProductCardResponse WithEngagementPreview(
        ProductCardResponse card,
        decimal listedPrice,
        decimal finalUnitPrice,
        decimal discountPercent,
        Guid? listedVendorId = null,
        decimal maxMarginPercent = 0m,
        bool hasTimedDiscount = false)
    {
        if (finalUnitPrice < 0 || listedPrice < 0)
        {
            return WithListedPrice(card, listedPrice, discountPercent, listedVendorId, maxMarginPercent);
        }

        ProductDisplayPrices percentPrices = ProductDisplayPricing.Compute(
            listedPrice,
            card.TaxPercent,
            discountPercent);
        decimal engagementNet = decimal.Round(finalUnitPrice, 2, MidpointRounding.AwayFromZero);
        decimal schemeMax = maxMarginPercent > 0 ? maxMarginPercent : discountPercent;

        if (card.TaxPercent > 0)
        {
            // Ceiling: Engagement exclusive unit is strictly below percent-derived exclusive.
            if (engagementNet > 0m && engagementNet < percentPrices.DiscountPrice)
            {
                decimal discountPrice = engagementNet;
                decimal finalPrice = discountPrice + TaxPolicy.CalculateLineTax(discountPrice, card.TaxPercent);
                decimal percent = discountPercent;
                if (percent <= 0 && percentPrices.BasePrice > 0)
                {
                    percent = decimal.Round(
                        (percentPrices.BasePrice - discountPrice) * 100m / percentPrices.BasePrice,
                        2,
                        MidpointRounding.AwayFromZero);
                }

                return ApplyPrices(
                    card,
                    new ProductDisplayPrices(listedPrice, percentPrices.BasePrice, discountPrice, finalPrice),
                    listedVendorId,
                    percent,
                    schemeMax > 0 ? schemeMax : percent,
                    hasTimedDiscount: hasTimedDiscount);
            }

            return ApplyPrices(
                card, percentPrices, listedVendorId, discountPercent, schemeMax,
                hasTimedDiscount: hasTimedDiscount);
        }

        if (engagementNet > 0m && engagementNet < percentPrices.DiscountPrice)
        {
            decimal noTaxPercent = discountPercent > 0
                ? discountPercent
                : decimal.Round(
                    (listedPrice - engagementNet) * 100m / listedPrice,
                    2,
                    MidpointRounding.AwayFromZero);
            var prices = new ProductDisplayPrices(
                listedPrice,
                listedPrice,
                engagementNet,
                engagementNet);
            return ApplyPrices(
                card,
                prices,
                listedVendorId,
                noTaxPercent,
                schemeMax > 0 ? schemeMax : noTaxPercent,
                hasTimedDiscount: hasTimedDiscount);
        }

        return ApplyPrices(
            card, percentPrices, listedVendorId, discountPercent, schemeMax,
            hasTimedDiscount: hasTimedDiscount);
    }

    private static ProductCardResponse ApplyPrices(
        ProductCardResponse card,
        ProductDisplayPrices prices,
        Guid? listedVendorId,
        decimal discountPercent,
        decimal schemeMaxMarginPercent,
        Guid? listedVendorBranchId = null,
        Guid? listedVendorProductId = null,
        Guid? listedPriceId = null,
        bool hasTimedDiscount = false)
    {
        // currentMarginPercent = (listPrice - finalPrice) / listPrice
        // listPrice is vendor VendorPrices.Price when active, else catalog product price.
        decimal current = ProductCardMargins.CurrentPercent(prices.Price, prices.FinalPrice);
        decimal max = ProductCardMargins.MaxPercent(schemeMaxMarginPercent, current);
        return card with
        {
            Price = prices.Price,
            BasePrice = prices.BasePrice,
            DiscountPrice = prices.DiscountPrice,
            FinalPrice = prices.FinalPrice,
            PackPrice = prices.BasePrice * card.PackSize,
            DiscountPercent = discountPercent,
            HasTimedDiscount = hasTimedDiscount,
            MaxMarginPercent = max,
            CurrentMarginPercent = current,
            ListedVendorId = listedVendorId ?? card.ListedVendorId,
            ListedVendorBranchId = listedVendorBranchId ?? card.ListedVendorBranchId,
            ListedVendorProductId = listedVendorProductId ?? card.ListedVendorProductId,
            ListedPriceId = listedPriceId ?? card.ListedPriceId
        };
    }
}
