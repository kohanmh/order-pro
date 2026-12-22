using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletLedger;

internal sealed class GetWalletLedgerQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetWalletLedgerQuery, PaginatedResult<WalletLedgerResponse>>
{
    public async Task<Result<PaginatedResult<WalletLedgerResponse>>> Handle(
        GetWalletLedgerQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string baseSql =
            """
            FROM [finance].WalletLedger
            WHERE (@CustomerId IS NULL OR CustomerId = @CustomerId)
              AND (
                    @Search IS NULL
                    OR Operation LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), Id) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), CustomerId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), OrderId) LIKE N'%' + @Search + N'%'
                  )
            """;

        var filter = new { request.CustomerId, Search = search };

        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            $"SELECT COUNT(*) {baseSql};",
            filter,
            cancellationToken: cancellationToken));

        string dataSql =
            $"""
            SELECT
                Id AS {nameof(WalletLedgerResponse.Id)},
                CustomerId AS {nameof(WalletLedgerResponse.CustomerId)},
                OrderId AS {nameof(WalletLedgerResponse.OrderId)},
                Operation AS {nameof(WalletLedgerResponse.Operation)},
                AmountMinorUnits AS {nameof(WalletLedgerResponse.AmountMinorUnits)},
                OccurredAtUtc AS {nameof(WalletLedgerResponse.OccurredAtUtc)}
            {baseSql}
            ORDER BY OccurredAtUtc DESC, Id DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        var parameters = new
        {
            filter.CustomerId,
            filter.Search,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        List<WalletLedgerResponse> rows = (await connection.QueryAsync<WalletLedgerResponse>(
            new CommandDefinition(dataSql, parameters, cancellationToken: cancellationToken))).AsList();

        return new PaginatedResult<WalletLedgerResponse>(rows, page, pageSize, totalCount);
    }
}
