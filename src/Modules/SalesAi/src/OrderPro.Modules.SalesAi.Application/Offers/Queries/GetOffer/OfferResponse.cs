using OrderPro.Modules.SalesAi.Application.Offers.Queries.ListOffers;

namespace OrderPro.Modules.SalesAi.Application.Offers.Queries.GetOffer;

public sealed record OfferResponse(
    Guid Id,
    OfferNamedRef Customer,
    OfferNamedRef? Store,
    OfferNamedRef? Product,
    OfferNamedRef? Policy,
    OfferNamedRef? User,
    OfferNamedRef? Opportunity,
    string OfferKind,
    string TermsJson,
    decimal Amount,
    decimal ListPrice,
    decimal DiscountPercent,
    int SuggestedQuantity,
    string Pitch,
    string Reason,
    string Status,
    string ApprovalStatus,
    DateTime? ExpiresAtUtc,
    DateTime? PresentedAtUtc,
    DateTime? AcceptedAtUtc,
    DateTime? AppliedAtUtc,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);
