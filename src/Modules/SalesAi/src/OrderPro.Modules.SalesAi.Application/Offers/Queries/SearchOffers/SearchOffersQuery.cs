using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.SalesAi.Application.Offers.Queries.SearchOffers;

public sealed record SearchOffersQuery(string? Search, int Limit, string? Cursor)
    : IQuery<SearchOffersResponse>;
