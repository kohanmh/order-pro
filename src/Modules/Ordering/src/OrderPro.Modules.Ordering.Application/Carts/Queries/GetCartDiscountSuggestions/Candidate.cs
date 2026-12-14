using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

internal sealed record Candidate(
    Guid ItemId,
    VerifiedQuote Offer,
    CatalogDiscountFacts Facts,
    int CurrentQuantity,
    int Quantity,
    long UnitPriceMinorUnits)
{
    internal bool IsExisting => CurrentQuantity > 0;
}
