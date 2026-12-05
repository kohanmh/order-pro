using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Abstractions.Customers;
using OrderPro.Modules.Finance.Application.Wallets;

namespace OrderPro.Modules.Finance.Application.Wallets.Queries.GetWallets;

internal sealed class GetWalletsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICustomerFinancialAccessClient customers)
    : IQueryHandler<GetWalletsQuery, PaginatedResult<WalletAdminResponse>>
{
    public async Task<Result<PaginatedResult<WalletAdminResponse>>> Handle(
        GetWalletsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);

        Guid? customerId = request.CustomerId is Guid id && id != Guid.Empty ? id : null;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string baseSql =
            """
            FROM [finance].Wallets AS w
            WHERE
                (@CustomerId IS NULL OR w.CustomerId = @CustomerId)
                AND (
                    @Search IS NULL
                    OR @Search = ''
                    OR CONVERT(nvarchar(36), w.CustomerId) LIKE '%' + @Search + '%'
                    OR CONVERT(nvarchar(36), w.Id) LIKE '%' + @Search + '%'
                )
            """;

        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            $"SELECT COUNT(*) {baseSql};",
            new { CustomerId = customerId, Search = term }, cancellationToken: cancellationToken));

        string dataSql =
            $"""
            SELECT
                w.Id,
                w.CustomerId,
                w.BalanceMinorUnits,
                w.IsActive
            {baseSql}
            ORDER BY w.Id
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<WalletRow> rows = (await connection.QueryAsync<WalletRow>(new CommandDefinition(
            dataSql,
            new
            {
                CustomerId = customerId,
                Search = term,
                Offset = (page - 1) * pageSize,
                PageSize = pageSize
            }, cancellationToken: cancellationToken))).AsList();

        if (rows.Count == 0)
        {
            return new PaginatedResult<WalletAdminResponse>([], page, pageSize, totalCount);
        }

        Guid[] customerIds = [.. rows.Select(r => r.CustomerId).Distinct()];
        IReadOnlyDictionary<Guid, string> names = await customers.GetCustomerNamesAsync(
            customerIds,
            request.AccessToken,
            cancellationToken);

        var items = rows
            .Select(r => new WalletAdminResponse(
                r.Id,
                r.CustomerId,
                r.BalanceMinorUnits,
                r.IsActive,
                new WalletCustomerResponse(
                    r.CustomerId,
                    names.GetValueOrDefault(r.CustomerId) ?? string.Empty)))
            .ToList();

        return new PaginatedResult<WalletAdminResponse>(items, page, pageSize, totalCount);
    }

    private sealed record WalletRow(Guid Id, Guid CustomerId, long BalanceMinorUnits, bool IsActive);
}
