using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Identity.PublicApi;

using OrderPro.Modules.FieldSales.Application.Visits.Queries.GetAdminVisits;
using OrderPro.Modules.FieldSales.Application.Visits;
using OrderPro.Modules.FieldSales.Application.Visits.Queries;
using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.Modules.FieldSales.Application.Visits.Queries.Persistence;

internal partial interface IVisitQueryRepository : IQueryRepository
{
    Task<(int TotalCount, List<AdminRouteVisitResponse> Rows)> GetAdminVisitsAsync(GetAdminVisitsQuery request, int page, int pageSize, string? search, bool hasUserMatch, Guid[] matchedUserIds, bool hasCustomerMatch, Guid[] matchedCustomerIds, bool hasStoreMatch, Guid[] matchedStoreIds, CancellationToken cancellationToken);
}
