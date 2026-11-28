using OrderPro.Modules.Pricing.Domain.OfferDisplayPricings;
using OrderPro.Modules.Pricing.Application.Abstractions.Catalog;
using OrderPro.Modules.Pricing.Application.Quotes.Queries.ResolveVerifiedOfferQuote;

namespace OrderPro.Modules.Pricing.Application.Quotes.Queries.Shared;

internal static class OfferPriceBreakdown
{
    public static OfferPriceResponse FromListed(
        decimal listedSellPrice,
        ProductLookupDto? catalog)
    {
        decimal taxPercent = catalog?.TaxPercent ?? 0m;
        decimal discountPercent = catalog?.DiscountPercent ?? 0m;
        decimal schemeMax = catalog?.MaxMarginPercent ?? 0m;
        OfferDisplayPrices prices = OfferDisplayPricing.Compute(
            listedSellPrice,
            taxPercent,
            discountPercent,
            schemeMax);
        return OfferPriceResponse.From(prices);
    }
}
