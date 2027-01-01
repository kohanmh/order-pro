namespace OrderPro.Modules.SalesAi.Application.Offers.Queries.SearchOffers;

public sealed record SearchOffersRow(Guid Id, string Pitch, string OfferKind, DateTime CreatedAtUtc);
