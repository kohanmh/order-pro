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
        decimal maxMarginPercent = 0m)
    {
        ProductDisplayPrices prices = ProductDisplayPricing.Compute(listedPrice, card.TaxPercent, discountPercent);
        return ApplyPrices(
            card,
            prices,
            listedVendorId,
            discountPercent,
            maxMarginPercent > 0 ? maxMarginPercent : discountPercent);
    }

    /// <summary>
    /// Applies Engagement's absolute unit final when a discount ceiling binds.
    /// Re-deriving only from a rounded percent can drift from the capped amount.
    /// When tax is active, Catalog sent the exclusive base to Engagement, so
    /// <paramref name="finalUnitPrice"/> is the discounted net unit — re-apply tax.
    /// </summary>
    public static ProductCardResponse WithEngagementPreview(
        ProductCardResponse card,
        decimal listedPrice,
        decimal finalUnitPrice,
        decimal discountPercent,
        Guid? listedVendorId = null,
        decimal maxMarginPercent = 0m)
    {
        if (finalUnitPrice < 0 || listedPrice < 0)
        {
            return WithListedPrice(card, listedPrice, discountPercent, listedVendorId, maxMarginPercent);
        }

        if (card.TaxPercent > 0)
        {
            decimal basePrice = TaxPolicy.NetFromGross(listedPrice, card.TaxPercent);
            if (finalUnitPrice >= basePrice)
            {
                return WithListedPrice(card, listedPrice, discountPercent, listedVendorId, maxMarginPercent);
            }

            decimal discountPrice = finalUnitPrice;
            decimal finalPrice = discountPrice + TaxPolicy.CalculateLineTax(discountPrice, card.TaxPercent);
            decimal percent = discountPercent;
            if (percent <= 0 && basePrice > 0)
            {
                percent = decimal.Round(
                    (basePrice - discountPrice) * 100m / basePrice,
                    2,
                    MidpointRounding.AwayFromZero);
            }

            return ApplyPrices(
                card,
                new ProductDisplayPrices(listedPrice, basePrice, discountPrice, finalPrice),
                listedVendorId,
                percent,
                maxMarginPercent > 0 ? maxMarginPercent : percent);
        }

        if (finalUnitPrice >= listedPrice)
        {
            return WithListedPrice(card, listedPrice, discountPercent, listedVendorId, maxMarginPercent);
        }

        decimal noTaxPercent = discountPercent > 0
            ? discountPercent
            : decimal.Round(
                (listedPrice - finalUnitPrice) * 100m / listedPrice,
                2,
                MidpointRounding.AwayFromZero);
        var prices = new ProductDisplayPrices(
            listedPrice,
            listedPrice,
            finalUnitPrice,
            finalUnitPrice);
        return ApplyPrices(
            card,
            prices,
            listedVendorId,
            noTaxPercent,
            maxMarginPercent > 0 ? maxMarginPercent : noTaxPercent);
    }

    private static ProductCardResponse ApplyPrices(
        ProductCardResponse card,
        ProductDisplayPrices prices,
        Guid? listedVendorId,
        decimal discountPercent,
        decimal schemeMaxMarginPercent)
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
            MaxMarginPercent = max,
            CurrentMarginPercent = current,
            ListedVendorId = listedVendorId ?? card.ListedVendorId
        };
    }
}
