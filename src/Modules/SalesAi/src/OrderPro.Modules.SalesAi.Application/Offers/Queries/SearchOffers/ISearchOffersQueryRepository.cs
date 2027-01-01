namespace OrderPro.Modules.SalesAi.Application.Offers.Queries.SearchOffers;

public interface ISearchOffersQueryRepository
{
    Task<List<SearchOffersRow>> ReadAsync(string? search, OfferSearchCursor? cursor, int limit, CancellationToken cancellationToken);
}
