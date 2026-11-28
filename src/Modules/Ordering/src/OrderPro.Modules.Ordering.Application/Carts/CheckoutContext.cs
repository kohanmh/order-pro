using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Customers;
using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;

namespace OrderPro.Modules.Ordering.Application.Carts;

internal sealed class CheckoutContext
{
    public required Cart Cart { get; init; }
    public required IReadOnlyList<CartItem> Items { get; init; }
    public required CustomerDiscountFacts Audience { get; init; }
    public required IReadOnlyDictionary<Guid, CatalogDiscountFacts> Facts { get; init; }
    public required IReadOnlyList<VerifiedQuote> LiveQuotes { get; init; }
    public required IReadOnlyDictionary<Guid, VerifiedQuote> QuotesByVendorProduct { get; init; }
    public required IReadOnlyList<DiscountQuoteLine> QuoteLines { get; init; }
    public required string SnapshotFingerprint { get; init; }
}
