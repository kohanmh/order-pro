namespace OrderPro.Modules.SalesAi.Application.Offers.Queries.ListOffers;

public sealed record ListOffersRow(
        Guid Id,
        Guid CustomerId,
        Guid? StoreId,
        Guid ProductId,
        string OfferKind,
        string Status,
        int SuggestedQuantity,
        decimal Amount,
        decimal DiscountPercent,
        DateTime? ExpiresAtUtc,
        DateTime CreatedAtUtc);
