using OrderPro.Modules.FieldSales.Application.Visits.Queries.Persistence;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Identity.PublicApi;

namespace OrderPro.Modules.FieldSales.Application.Visits.Queries.GetAdminVisits;

internal sealed class GetAdminVisitsQueryHandler(
    IVisitQueryRepository queries,
    IIdentityUserDirectoryApi identity,
    ICustomerDirectoryApi customers)
    : IQueryHandler<GetAdminVisitsQuery, PaginatedResult<AdminRouteVisitResponse>>
{
    public async Task<Result<PaginatedResult<AdminRouteVisitResponse>>> Handle(
        GetAdminVisitsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        Guid[] matchedUserIds = [];
        Guid[] matchedCustomerIds = [];
        Guid[] matchedStoreIds = [];
        if (search is not null)
        {
            Task<IReadOnlyList<Guid>> usersTask = identity.SearchUserIdsAsync(search, cancellationToken);
            Task<IReadOnlyList<Guid>> customersTask = customers.SearchCustomerIdsAsync(search, cancellationToken);
            Task<IReadOnlyList<Guid>> storesTask = customers.SearchStoreIdsAsync(search, cancellationToken);
            await Task.WhenAll(usersTask, customersTask, storesTask);
            matchedUserIds = [.. (await usersTask).Where(id => id != Guid.Empty).Distinct()];
            matchedCustomerIds = [.. (await customersTask).Where(id => id != Guid.Empty).Distinct()];
            matchedStoreIds = [.. (await storesTask).Where(id => id != Guid.Empty).Distinct()];
        }

        bool hasUserMatch = matchedUserIds.Length > 0;
        bool hasCustomerMatch = matchedCustomerIds.Length > 0;
        bool hasStoreMatch = matchedStoreIds.Length > 0;

        (int totalCount, List<AdminRouteVisitResponse> rows) = await queries.GetAdminVisitsAsync(request, page, pageSize, search, hasUserMatch, matchedUserIds, hasCustomerMatch, matchedCustomerIds, hasStoreMatch, matchedStoreIds, cancellationToken);
        return new PaginatedResult<AdminRouteVisitResponse>(rows, page, pageSize, totalCount);
    }
}
