using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.Modules.SalesAi.Application.Visits.Queries.ListVisits;

public interface IListVisitsQueryRepository : IQueryRepository
{
    Task<(int TotalCount, List<ListVisitsRow> Rows)> ReadAsync(ListVisitsQuery request, int page, int pageSize, string? search, bool hasUserMatch, bool hasCustomerMatch, bool hasStoreMatch, Guid[] matchedUserIds, Guid[] matchedCustomerIds, Guid[] matchedStoreIds, CancellationToken cancellationToken);
}
