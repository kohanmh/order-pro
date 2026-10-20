namespace OrderPro.Modules.SalesAi.Application.Offers.Queries.SearchOffers;

public sealed record SearchOffersResponse(
    IReadOnlyList<SearchOfferResponse> Items,
    string? NextCursor,
    bool HasNextPage);

public sealed record SearchOfferResponse(Guid Id, string Name);
