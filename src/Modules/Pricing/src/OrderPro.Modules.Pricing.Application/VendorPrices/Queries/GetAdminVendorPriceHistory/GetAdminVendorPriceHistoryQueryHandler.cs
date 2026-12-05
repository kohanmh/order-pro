using OrderPro.Modules.Pricing.Domain.VendorPrices;

namespace OrderPro.Modules.Pricing.Application.VendorPrices.Queries.GetAdminVendorPriceHistory;

internal sealed class GetAdminVendorPriceHistoryQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminVendorPriceHistoryQuery, IReadOnlyList<VendorPriceHistoryResponse>>
{
    public async Task<Result<IReadOnlyList<VendorPriceHistoryResponse>>> Handle(
        GetAdminVendorPriceHistoryQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        bool exists = await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
            """
            SELECT CASE
                WHEN EXISTS (SELECT 1 FROM [pricing].VendorPrices WHERE Id = @Id)
                THEN CAST(1 AS bit)
                ELSE CAST(0 AS bit)
            END;
            """,
            new { Id = request.VendorPriceId },
            cancellationToken: cancellationToken));

        if (!exists)
        {
            return Result.Failure<IReadOnlyList<VendorPriceHistoryResponse>>(
                VendorPriceErrors.NotFound(request.VendorPriceId));
        }

        const string sql =
            """
            SELECT
                Id,
                VendorPriceId,
                VendorProductId,
                CustomerId,
                StoreId,
                MinimumQuantity,
                Price,
                UnitCost,
                ValidFromUtc,
                ValidUntilUtc,
                IsActive,
                ChangeKind,
                ChangedByUserId,
                ChangedAtUtc,
                CASE
                    WHEN StoreId IS NOT NULL THEN 'store'
                    WHEN CustomerId IS NOT NULL THEN 'customer'
                    ELSE 'global'
                END AS ScopeKind
            FROM [pricing].VendorPriceHistories
            WHERE VendorPriceId = @VendorPriceId
            ORDER BY ChangedAtUtc DESC, Id DESC;
            """;

        List<VendorPriceHistoryResponse> rows = (await connection.QueryAsync<VendorPriceHistoryResponse>(
            new CommandDefinition(
                sql,
                new { request.VendorPriceId },
                cancellationToken: cancellationToken))).AsList();

        return rows;
    }
}
