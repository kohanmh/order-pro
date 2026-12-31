using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Identity.PublicApi;
using OrderPro.Modules.SalesAi.Application.Abstractions.Customers;
using OrderPro.Modules.SalesAi.Application.Abstractions.Identity;

namespace OrderPro.Modules.SalesAi.Application.Visits.Queries.ListVisits;

internal sealed class ListVisitsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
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

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string fromSql =
            """
            FROM [salesai].VisitSlots AS v
            WHERE (@VisitorUserId IS NULL OR v.VisitorUserId = @VisitorUserId)
              AND (@CustomerId IS NULL OR v.CustomerId = @CustomerId)
              AND (@StoreId IS NULL OR v.StoreId = @StoreId)
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), v.Id) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), v.VisitorUserId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), v.CustomerId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), v.StoreId) LIKE N'%' + @Search + N'%'
                    OR LOWER(v.Status) LIKE N'%' + LOWER(@Search) + N'%'
                    OR (@HasUserMatch = 1 AND v.VisitorUserId IN @UserIds)
                    OR (@HasCustomerMatch = 1 AND v.CustomerId IN @CustomerIds)
                    OR (@HasStoreMatch = 1 AND v.StoreId IN @StoreIds)
                  )
            """;
        var parameters = new
        {
            request.VisitorUserId,
            request.CustomerId,
            request.StoreId,
            Search = search,
            HasUserMatch = hasUserMatch ? 1 : 0,
            HasCustomerMatch = hasCustomerMatch ? 1 : 0,
            HasStoreMatch = hasStoreMatch ? 1 : 0,
            UserIds = hasUserMatch ? matchedUserIds : [Guid.Empty],
            CustomerIds = hasCustomerMatch ? matchedCustomerIds : [Guid.Empty],
            StoreIds = hasStoreMatch ? matchedStoreIds : [Guid.Empty],
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        int totalCount = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition($"SELECT COUNT(*) {fromSql};", parameters, cancellationToken: cancellationToken));

        const string dataSql =
            $"""
            SELECT
                v.Id,
                v.VisitorUserId,
                v.CustomerId,
                v.StoreId,
                v.StartsAtUtc,
                v.EndsAtUtc,
                v.Status,
                v.DraftLinesJson,
                v.OutreachJson
            {fromSql}
            ORDER BY v.StartsAtUtc DESC, v.Id DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<VisitRow> rows = (await connection.QueryAsync<VisitRow>(
            new CommandDefinition(
                dataSql,
                parameters,
                cancellationToken: cancellationToken))).AsList();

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

    private sealed record VisitRow(
        Guid Id,
        Guid VisitorUserId,
        Guid? CustomerId,
        Guid? StoreId,
        DateTime StartsAtUtc,
        DateTime EndsAtUtc,
        string Status,
        string DraftLinesJson,
        string OutreachJson);
}
