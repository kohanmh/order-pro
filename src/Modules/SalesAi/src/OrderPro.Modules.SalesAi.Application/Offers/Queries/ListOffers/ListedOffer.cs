namespace OrderPro.Modules.SalesAi.Application.Offers.Queries.ListOffers;

public sealed record ListedOffer(
    Guid Id,
    OfferNamedRef Customer,
    OfferNamedRef? Store,
    OfferNamedRef? Product,
    string OfferKind,
    string Status,
    int SuggestedQuantity,
    decimal Amount,
    decimal DiscountPercent,
    DateTime? ExpiresAtUtc,
    DateTime CreatedAtUtc);
