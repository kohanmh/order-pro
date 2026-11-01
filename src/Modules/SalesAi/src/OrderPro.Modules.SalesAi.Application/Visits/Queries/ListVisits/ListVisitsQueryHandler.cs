using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Application.Abstractions.Customers;
using OrderPro.Modules.SalesAi.Application.Abstractions.Identity;

namespace OrderPro.Modules.SalesAi.Application.Visits.Queries.ListVisits;

internal sealed class ListVisitsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICustomerDirectoryClient customers,
    IUserDirectoryClient users) : IQueryHandler<ListVisitsQuery, PaginatedResult<ListedVisit>>
{
    public async Task<Result<PaginatedResult<ListedVisit>>> Handle(
        ListVisitsQuery request,
        CancellationToken cancellationToken)
    {
        int page = request.Page < 1 ? 1 : request.Page;
        int pageSize = request.PageSize switch
        {
            < 1 => 10,
            > 100 => 100,
            _ => request.PageSize
        };

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string fromSql =
            """
            FROM [salesai].VisitSlots AS v
            WHERE (@VisitorUserId IS NULL OR v.VisitorUserId = @VisitorUserId)
              AND (@CustomerId IS NULL OR v.CustomerId = @CustomerId)
              AND (@StoreId IS NULL OR v.StoreId = @StoreId)
            """;
        var parameters = new
        {
            request.VisitorUserId,
            request.CustomerId,
            request.StoreId,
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
