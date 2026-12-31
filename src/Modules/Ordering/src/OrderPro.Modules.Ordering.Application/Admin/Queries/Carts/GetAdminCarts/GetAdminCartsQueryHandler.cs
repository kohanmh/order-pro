using OrderPro.Modules.Ordering.Application.Admin.Queries.Persistence;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Identity.PublicApi;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminCarts;

internal sealed class GetAdminCartsQueryHandler(
    IAdminQueryRepository repository,
    IIdentityUserDirectoryApi identity,
    ICustomerDirectoryApi customers)
    : IQueryHandler<GetAdminCartsQuery, PaginatedResult<AdminCartResponse>>
{
    public async Task<Result<PaginatedResult<AdminCartResponse>>> Handle(
        GetAdminCartsQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        Guid? customerId = request.CustomerId is Guid id && id != Guid.Empty ? id : null;
        string occupancy = (request.Occupancy ?? string.Empty).Trim().ToLowerInvariant();
        bool emptyOnly = occupancy is "empty" or "cleared";
        bool occupiedOnly = occupancy is "occupied" or "has-items";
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
            matchedUserIds = [.. (await usersTask).Where(item => item != Guid.Empty).Distinct()];
            matchedCustomerIds = [.. (await customersTask).Where(item => item != Guid.Empty).Distinct()];
            matchedStoreIds = [.. (await storesTask).Where(item => item != Guid.Empty).Distinct()];
        }

        bool hasUserMatch = matchedUserIds.Length > 0;
        bool hasCustomerMatch = matchedCustomerIds.Length > 0;
        bool hasStoreMatch = matchedStoreIds.Length > 0;

        (int totalCount, IReadOnlyList<CartListRow> rows) = await repository.GetAdminCartsAsync(customerId, occupiedOnly, emptyOnly, search, hasUserMatch, hasCustomerMatch, hasStoreMatch, matchedUserIds, matchedCustomerIds, matchedStoreIds, page, pageSize, cancellationToken);

        if (rows.Count == 0)
        {
            return new PaginatedResult<AdminCartResponse>([], page, pageSize, totalCount);
        }

        Guid[] userIds = rows.Select(row => row.UserId).Where(rowId => rowId != Guid.Empty).Distinct().ToArray();
        Guid[] customerIds = rows.Select(row => row.CustomerId).Where(rowId => rowId != Guid.Empty).Distinct().ToArray();
        Guid[] storeIds = rows
            .Where(row => row.StoreId is Guid storeId && storeId != Guid.Empty)
            .Select(row => row.StoreId!.Value)
            .Distinct()
            .ToArray();

        IReadOnlyDictionary<Guid, IdentityUserLookup> userMap = userIds.Length == 0
            ? new Dictionary<Guid, IdentityUserLookup>()
            : await identity.GetUsersByIdsAsync(userIds, cancellationToken);
        IReadOnlyDictionary<Guid, string> customerMap = customerIds.Length == 0
            ? new Dictionary<Guid, string>()
            : await customers.GetCustomerNamesAsync(customerIds, cancellationToken);
        IReadOnlyDictionary<Guid, string> storeMap = storeIds.Length == 0
            ? new Dictionary<Guid, string>()
            : await customers.GetStoreNamesAsync(storeIds, cancellationToken);

        List<AdminCartResponse> items =
        [
            .. rows.Select(row =>
            {
                userMap.TryGetValue(row.UserId, out IdentityUserLookup? user);
                string fullname = user is null
                    ? string.Empty
                    : $"{user.FirstName} {user.LastName}".Trim();
                customerMap.TryGetValue(row.CustomerId, out string? customerName);
                string storeName = row.StoreId is Guid storeId && storeMap.TryGetValue(storeId, out string? name)? name: string.Empty;
                return new AdminCartResponse(
                    row.Id,
                    new AdminCartUserResponse(row.UserId, fullname, user?.Mobile ?? string.Empty),
                    customerName ?? string.Empty,
                    storeName,
                    row.ItemCount,
                    row.CreatedAtUtc,
                    row.UpdatedAtUtc,
                    row.CouponCodes);
            })
        ];

        return new PaginatedResult<AdminCartResponse>(items, page, pageSize, totalCount);
    }

    internal sealed record CartListRow(
        Guid Id,
        Guid UserId,
        Guid CustomerId,
        Guid? StoreId,
        int ItemCount,
        DateTime CreatedAtUtc,
        DateTime UpdatedAtUtc,
        string CouponCodes);
}
