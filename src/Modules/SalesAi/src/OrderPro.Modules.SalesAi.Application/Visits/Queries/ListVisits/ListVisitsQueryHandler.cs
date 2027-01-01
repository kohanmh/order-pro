using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Identity.PublicApi;
using OrderPro.Modules.SalesAi.Application.Abstractions.Customers;
using OrderPro.Modules.SalesAi.Application.Abstractions.Identity;

namespace OrderPro.Modules.SalesAi.Application.Visits.Queries.ListVisits;

internal sealed class ListVisitsQueryHandler(
    IListVisitsQueryRepository repository,
    ICustomerDirectoryClient customers,
    IUserDirectoryClient users,
    ICustomerDirectoryApi customerApi,
    IIdentityUserDirectoryApi identity) : IQueryHandler<ListVisitsQuery, PaginatedResult<ListedVisit>>
{
    public async Task<Result<PaginatedResult<ListedVisit>>> Handle(
        ListVisitsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        Guid[] matchedUserIds = [];
        Guid[] matchedCustomerIds = [];
        Guid[] matchedStoreIds = [];
        if (search is not null)
        {
            Task<IReadOnlyList<Guid>> usersTask = identity.SearchUserIdsAsync(search, cancellationToken);
            Task<IReadOnlyList<Guid>> customersTask = customerApi.SearchCustomerIdsAsync(search, cancellationToken);
            Task<IReadOnlyList<Guid>> storesTask = customerApi.SearchStoreIdsAsync(search, cancellationToken);
            await Task.WhenAll(usersTask, customersTask, storesTask);
            matchedUserIds = [.. (await usersTask).Where(id => id != Guid.Empty).Distinct()];
            matchedCustomerIds = [.. (await customersTask).Where(id => id != Guid.Empty).Distinct()];
            matchedStoreIds = [.. (await storesTask).Where(id => id != Guid.Empty).Distinct()];
        }

        bool hasUserMatch = matchedUserIds.Length > 0;
        bool hasCustomerMatch = matchedCustomerIds.Length > 0;
        bool hasStoreMatch = matchedStoreIds.Length > 0;

        (int totalCount, List<ListVisitsRow> rows) = await repository.ReadAsync(request, page, pageSize, search, hasUserMatch, hasCustomerMatch, hasStoreMatch, matchedUserIds, matchedCustomerIds, matchedStoreIds, cancellationToken);

        Guid[] visitorIds = [.. rows.Select(row => row.VisitorUserId).Where(id => id != Guid.Empty).Distinct()];
        Guid[] customerIds =
        [
            .. rows.Select(row => row.CustomerId)
                .Where(id => id is Guid value && value != Guid.Empty)
                .Select(id => id!.Value)
                .Distinct()
        ];
        Guid[] storeIds =
        [
            .. rows.Select(row => row.StoreId)
                .Where(id => id is Guid value && value != Guid.Empty)
                .Select(id => id!.Value)
                .Distinct()
        ];

        Task<IReadOnlyDictionary<Guid, string>> visitorNamesTask =
            users.GetUserNamesAsync(visitorIds, cancellationToken);
        Task<IReadOnlyDictionary<Guid, string>> customerNamesTask =
            customers.GetCustomerNamesAsync(customerIds, cancellationToken);
        Task<IReadOnlyDictionary<Guid, string>> storeNamesTask =
            customers.GetStoreNamesAsync(storeIds, cancellationToken);

        await Task.WhenAll(visitorNamesTask, customerNamesTask, storeNamesTask);

        IReadOnlyDictionary<Guid, string> visitorNames = await visitorNamesTask;
        IReadOnlyDictionary<Guid, string> customerNames = await customerNamesTask;
        IReadOnlyDictionary<Guid, string> storeNames = await storeNamesTask;

        List<ListedVisit> items =
        [
            .. rows.Select(row => new ListedVisit(
                row.Id,
                Named(row.VisitorUserId, visitorNames),
                NamedOrNull(row.CustomerId, customerNames),
                NamedOrNull(row.StoreId, storeNames),
                row.StartsAtUtc,
                row.EndsAtUtc,
                row.Status,
                row.DraftLinesJson,
                row.OutreachJson))
        ];

        return new PaginatedResult<ListedVisit>(items, page, pageSize, totalCount);
    }

    private static VisitNamedRef Named(Guid id, IReadOnlyDictionary<Guid, string> names) =>
        new(id, names.TryGetValue(id, out string? name) ? name : string.Empty);

    private static VisitNamedRef? NamedOrNull(Guid? id, IReadOnlyDictionary<Guid, string> names) =>
        id is Guid value && value != Guid.Empty ? Named(value, names) : null;


}
