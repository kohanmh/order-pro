using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Ordering.Application.Intelligence.Queries.GetIntelligenceCarts;

internal sealed class GetIntelligenceCartsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetIntelligenceCartsQuery, IReadOnlyList<IntelligenceCartResponse>>
{
    public async Task<Result<IReadOnlyList<IntelligenceCartResponse>>> Handle(
        GetIntelligenceCartsQuery request,
        CancellationToken cancellationToken)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string sql =
            """
            SELECT TOP (500)
                c.[Id],
                c.[UserId],
                c.[CustomerId],
                c.[StoreId],
                (SELECT COUNT(*) FROM [ordering].CartItems AS i WHERE i.CartId = c.Id) AS ItemCount,
                (SELECT ISNULL(SUM(CAST(i.UnitPriceMinorUnits AS bigint) * i.Quantity), 0)
                 FROM [ordering].CartItems AS i WHERE i.CartId = c.Id) AS SubtotalMinorUnits,
                ISNULL((SELECT TOP (1) i.Currency FROM [ordering].CartItems AS i WHERE i.CartId = c.Id), '') AS Currency,
                c.UpdatedAtUtc
            FROM [ordering].Carts AS c
            WHERE (@CustomerId IS NULL OR c.[CustomerId] = @CustomerId)
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), c.[Id]) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), c.[UserId]) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), c.[CustomerId]) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), c.[StoreId]) LIKE N'%' + @Search + N'%'
                    OR EXISTS (
                        SELECT 1
                        FROM [ordering].CartItems AS i
                        WHERE i.CartId = c.Id
                          AND LOWER(i.Currency) LIKE N'%' + LOWER(@Search) + N'%'
                    )
                  )
            ORDER BY c.[UpdatedAtUtc] DESC;
            """;

        List<IntelligenceCartResponse> rows =
            (await connection.QueryAsync<IntelligenceCartResponse>(
                new CommandDefinition(sql, new { request.CustomerId, Search = search }, cancellationToken: cancellationToken))).AsList();

        return rows;
    }
}
