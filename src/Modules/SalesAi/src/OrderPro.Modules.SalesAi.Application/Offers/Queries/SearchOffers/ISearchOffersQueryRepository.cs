using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.Modules.SalesAi.Application.Offers.Queries.SearchOffers;

public interface ISearchOffersQueryRepository : IQueryRepository
{
    Task<List<SearchOffersRow>> ReadAsync(string? search, OfferSearchCursor? cursor, int limit, CancellationToken cancellationToken);
}
