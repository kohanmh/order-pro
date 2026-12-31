using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Identity.PublicApi;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminCarts;

internal sealed class GetAdminCartsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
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

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string baseSql =
            """
            FROM [ordering].Carts AS c
            WHERE (@CustomerId IS NULL OR c.CustomerId = @CustomerId)
              AND (
                    @OccupiedOnly = 0
                    OR EXISTS (
                        SELECT 1
                        FROM [ordering].CartItems AS i
                        WHERE i.CartId = c.Id)
                  )
              AND (
                    @EmptyOnly = 0
                    OR NOT EXISTS (
                        SELECT 1
                        FROM [ordering].CartItems AS i
                        WHERE i.CartId = c.Id)
                  )
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), c.Id) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), c.UserId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), c.CustomerId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), c.StoreId) LIKE N'%' + @Search + N'%'
                    OR LOWER(ISNULL(c.CouponCodes, N'')) LIKE N'%' + LOWER(@Search) + N'%'
                    OR (@HasUserMatch = 1 AND c.UserId IN @UserIds)
                    OR (@HasCustomerMatch = 1 AND c.CustomerId IN @CustomerIds)
                    OR (@HasStoreMatch = 1 AND c.StoreId IN @StoreIds)
                  )
            """;
        var filterParameters = new
        {
            CustomerId = customerId,
            OccupiedOnly = occupiedOnly ? 1 : 0,
            EmptyOnly = emptyOnly ? 1 : 0,
            Search = search,
            HasUserMatch = hasUserMatch ? 1 : 0,
            HasCustomerMatch = hasCustomerMatch ? 1 : 0,
            HasStoreMatch = hasStoreMatch ? 1 : 0,
            UserIds = hasUserMatch ? matchedUserIds : [Guid.Empty],
            CustomerIds = hasCustomerMatch ? matchedCustomerIds : [Guid.Empty],
            StoreIds = hasStoreMatch ? matchedStoreIds : [Guid.Empty]
        };

        int totalCount = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition($"SELECT COUNT(*) {baseSql};", filterParameters, cancellationToken: cancellationToken));

        string dataSql =
            $"""
            SELECT
                c.Id AS {nameof(CartListRow.Id)},
                c.UserId AS {nameof(CartListRow.UserId)},
                c.CustomerId AS {nameof(CartListRow.CustomerId)},
                c.StoreId AS {nameof(CartListRow.StoreId)},
                (
                    SELECT COUNT(*)
                    FROM [ordering].CartItems AS i
                    WHERE i.CartId = c.Id
                ) AS {nameof(CartListRow.ItemCount)},
                c.CreatedAtUtc AS {nameof(CartListRow.CreatedAtUtc)},
                c.UpdatedAtUtc AS {nameof(CartListRow.UpdatedAtUtc)},
                c.CouponCodes AS {nameof(CartListRow.CouponCodes)}
            {baseSql}
            ORDER BY c.[UpdatedAtUtc] DESC, c.[Id] DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;
        var pagedParameters = new
        {
            filterParameters.CustomerId,
            filterParameters.OccupiedOnly,
            filterParameters.EmptyOnly,
            filterParameters.Search,
            filterParameters.HasUserMatch,
            filterParameters.HasCustomerMatch,
            filterParameters.HasStoreMatch,
            filterParameters.UserIds,
            filterParameters.CustomerIds,
            filterParameters.StoreIds,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };
        List<CartListRow> rows = (await connection.QueryAsync<CartListRow>(
            new CommandDefinition(dataSql, pagedParameters, cancellationToken: cancellationToken))).AsList();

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

    private sealed record CartListRow(
        Guid Id,
        Guid UserId,
        Guid CustomerId,
        Guid? StoreId,
        int ItemCount,
        DateTime CreatedAtUtc,
        DateTime UpdatedAtUtc,
        string CouponCodes);
}
