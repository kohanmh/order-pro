using OrderPro.Modules.Pricing.Domain.OfferDisplayPricings;
using System.Text.Json.Serialization;

namespace OrderPro.Modules.Pricing.Application.Quotes.Queries.ResolveVerifiedOfferQuote;

public sealed record VerifiedOfferQuoteResponse(
    Guid VendorProductId,
    Guid ProductId,
    Guid VendorId,
    Guid VendorBranchId,
    Guid PriceId,
    decimal SellPrice,
    decimal UnitCost,
    string PricingSource,
    string PricingReference,
    string VendorName,
    string VendorBranchName,
    string Currency,
    DateTime PricedAtUtc,
    DateTime ValidFromUtc,
    DateTime? ValidUntilUtc,
    int? OfferMinimumQuantity,
    IReadOnlyList<Guid>? SupportedPaymentMethodIds,
    IReadOnlyList<Guid>? SupportedDeliveryMethodIds,
    [property: JsonPropertyName("price")] OfferPriceResponse? Price = null);


/// <summary>
/// Display breakdown nested as JSON <c>price</c> (same shape as cart line price).
/// </summary>
public sealed record OfferPriceResponse(
    [property: JsonPropertyName("price")] decimal Price,
    [property: JsonPropertyName("basePrice")] decimal BasePrice,
    [property: JsonPropertyName("discountPrice")] decimal DiscountPrice,
    [property: JsonPropertyName("finalPrice")] decimal FinalPrice,
    [property: JsonPropertyName("maxMarginPercent")] decimal MaxMarginPercent,
    [property: JsonPropertyName("currentMarginPercent")] decimal CurrentMarginPercent)
{
    public static OfferPriceResponse From(OfferDisplayPrices prices) =>
        new(
            prices.Price,
            prices.BasePrice,
            prices.DiscountPrice,
            prices.FinalPrice,
            prices.MaxMarginPercent,
            prices.CurrentMarginPercent);
}