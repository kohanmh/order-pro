using OrderPro.Modules.Catalog.Domain.Products;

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
    /// Positive tax uses the listed gross and the discount percent:
    /// strip tax, discount the exact net, add tax, round once.
    /// A capped preview with no percent is turned back into that percent
    /// from the exact net so the payable is not the integer net plus a second tax round.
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
            decimal percent = discountPercent;
            if (percent <= 0 && listedPrice > 0 && finalUnitPrice >= 0)
            {
                decimal net = listedPrice * 100m / (100m + card.TaxPercent);
                percent = net <= 0m || finalUnitPrice >= net
                    ? 0m
                    : (net - finalUnitPrice) * 100m / net;
            }

            return WithListedPrice(card, listedPrice, percent, listedVendorId, maxMarginPercent);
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
