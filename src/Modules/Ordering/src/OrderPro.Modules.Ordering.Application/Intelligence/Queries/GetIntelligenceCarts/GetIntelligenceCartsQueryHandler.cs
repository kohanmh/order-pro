using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Ordering.Application.Intelligence.Queries.GetIntelligenceCarts;

internal sealed class GetIntelligenceCartsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetIntelligenceCartsQuery, IReadOnlyList<IntelligenceCartResponse>>
{
    public async Task<Result<IReadOnlyList<IntelligenceCartResponse>>> Handle(
        GetIntelligenceCartsQuery request,
        CancellationToken cancellationToken)
    {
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
            WHERE @CustomerId IS NULL OR c.[CustomerId] = @CustomerId
            ORDER BY c.[UpdatedAtUtc] DESC;
            """;

        List<IntelligenceCartResponse> rows =
            (await connection.QueryAsync<IntelligenceCartResponse>(new CommandDefinition(sql, new { request.CustomerId }, cancellationToken: cancellationToken))).AsList();

        return rows;
    }
}
