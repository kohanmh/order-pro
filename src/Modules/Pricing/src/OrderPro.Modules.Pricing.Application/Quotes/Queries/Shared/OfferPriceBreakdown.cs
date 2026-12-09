using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Pricing.Application.Quotes.Queries.ResolveVerifiedOfferQuote;
using OrderPro.Modules.Pricing.Domain.OfferDisplayPricings;

namespace OrderPro.Modules.Pricing.Application.Quotes.Queries.Shared;

internal static class OfferPriceBreakdown
{
    public static OfferPriceResponse FromListed(
        decimal listedSellPrice,
        CatalogProductLookupItem? catalog) =>
        FromPercents(
            listedSellPrice,
            catalog?.TaxPercent ?? 0m,
            catalog?.DiscountPercent ?? 0m,
            catalog?.MaxMarginPercent ?? 0m);

    private static OfferPriceResponse FromPercents(
        decimal listedSellPrice,
        decimal taxPercent,
        decimal discountPercent,
        decimal schemeMax)
    {
        OfferDisplayPrices prices = OfferDisplayPricing.Compute(
            listedSellPrice,
            taxPercent,
            discountPercent,
            schemeMax);
        return OfferPriceResponse.From(prices);
    }
}
