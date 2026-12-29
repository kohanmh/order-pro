using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Customers.PublicApi;

namespace OrderPro.Modules.Finance.Application.Wallets.Queries.GetWallets;

internal sealed class GetWalletsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICustomerDirectoryApi customers)
    : IQueryHandler<GetWalletsQuery, PaginatedResult<WalletAdminResponse>>
{
    public async Task<Result<PaginatedResult<WalletAdminResponse>>> Handle(
        GetWalletsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        Guid? customerId = request.CustomerId is Guid id && id != Guid.Empty ? id : null;

        Guid[] matchedCustomerIds = [];
        if (search is not null)
        {
            matchedCustomerIds =
            [
                .. (await customers.SearchCustomerIdsAsync(search, cancellationToken))
                    .Where(matchedId => matchedId != Guid.Empty)
                    .Distinct()
            ];
        }

        bool hasCustomerMatch = matchedCustomerIds.Length > 0;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string baseSql =
            """
            FROM [finance].Wallets AS w
            WHERE
                (@CustomerId IS NULL OR w.[CustomerId] = @CustomerId)
                AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), w.[CustomerId]) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), w.[Id]) LIKE N'%' + @Search + N'%'
                    OR (@HasCustomerMatch = 1 AND w.[CustomerId] IN @CustomerIds)
                )
            """;

        var filter = new
        {
            CustomerId = customerId,
            Search = search,
            HasCustomerMatch = hasCustomerMatch ? 1 : 0,
            CustomerIds = hasCustomerMatch ? matchedCustomerIds : [Guid.Empty]
        };

        int totalCount = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition($"SELECT COUNT(*) {baseSql};", filter, cancellationToken: cancellationToken));

        string dataSql =
            $"""
            SELECT
                w.[Id] AS {nameof(WalletRow.Id)},
                w.[CustomerId] AS {nameof(WalletRow.CustomerId)},
                w.[BalanceMinorUnits] AS {nameof(WalletRow.BalanceMinorUnits)},
                w.[IsActive] AS {nameof(WalletRow.IsActive)}
            {baseSql}
            ORDER BY w.[Id]
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;
        var parameters = new
        {
            filter.CustomerId,
            filter.Search,
            filter.HasCustomerMatch,
            filter.CustomerIds,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        List<WalletRow> rows = (await connection.QueryAsync<WalletRow>(
            new CommandDefinition(dataSql, parameters, cancellationToken: cancellationToken))).AsList();

        if (rows.Count == 0)
        {
            return new PaginatedResult<WalletAdminResponse>([], page, pageSize, totalCount);
        }

        Guid[] customerIds = [.. rows.Select(r => r.CustomerId).Distinct()];
        IReadOnlyDictionary<Guid, string> names = await customers.GetCustomerNamesAsync(
            customerIds,
            cancellationToken);

        var items = rows
            .Select(r => new WalletAdminResponse(
                r.Id,
                r.CustomerId,
                r.BalanceMinorUnits,
                r.IsActive,
                new WalletCustomerResponse(r.CustomerId, names.GetValueOrDefault(r.CustomerId) ?? string.Empty)))
            .ToList();

        return new PaginatedResult<WalletAdminResponse>(items, page, pageSize, totalCount);
    }

    private sealed record WalletRow(Guid Id, Guid CustomerId, long BalanceMinorUnits, bool IsActive);
}
