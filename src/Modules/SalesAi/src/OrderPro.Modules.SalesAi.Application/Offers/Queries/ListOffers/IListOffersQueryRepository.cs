namespace OrderPro.Modules.SalesAi.Application.Offers.Queries.ListOffers;

public interface IListOffersQueryRepository
{
    Task<(int TotalCount, List<ListOffersRow> Rows)> ReadAsync(ListOffersQuery request, int page, int pageSize, string? search, bool hasCustomerMatch, bool hasStoreMatch, bool hasProductMatch, bool hasKindMatch, bool hasStatusMatch, Guid[] matchedCustomerIds, Guid[] matchedStoreIds, Guid[] matchedProductIds, string[] matchedKinds, string[] matchedStatuses, CancellationToken cancellationToken);
}
