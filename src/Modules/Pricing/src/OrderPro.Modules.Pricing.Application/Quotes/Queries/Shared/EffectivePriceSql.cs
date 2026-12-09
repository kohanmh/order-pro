using System.Data;
using System.Text.Json;

namespace OrderPro.Modules.Pricing.Application.Quotes.Queries.Shared;

internal sealed record EffectivePriceRow(
    Guid Id,
    Guid VendorProductId,
    decimal Price,
    decimal UnitCost,
    int MinimumQuantity,
    DateTime ValidFromUtc,
    DateTime? ValidUntilUtc);

internal static class EffectivePriceSql
{
    internal const string SelectSql =
        """
        SELECT TOP 1
            p.Id,
            p.VendorProductId,
            p.Price,
            p.UnitCost,
            p.MinimumQuantity,
            p.ValidFromUtc,
            p.ValidUntilUtc
        FROM [pricing].VendorPrices AS p
        WHERE p.VendorProductId = @VendorProductId
          AND p.IsActive = 1
          AND p.ValidFromUtc <= @AtUtc
          AND (p.ValidUntilUtc IS NULL OR p.ValidUntilUtc > @AtUtc)
          AND p.MinimumQuantity <= @Quantity
          AND (
                (p.CustomerId IS NULL AND p.StoreId IS NULL)
                OR (@CustomerId IS NOT NULL AND p.CustomerId = @CustomerId AND p.StoreId IS NULL)
                OR (@StoreId IS NOT NULL AND p.CustomerId = @CustomerId AND p.StoreId = @StoreId)
              )
        ORDER BY
            CASE
                WHEN @StoreId IS NOT NULL AND p.StoreId = @StoreId THEN 3
                WHEN @CustomerId IS NOT NULL AND p.CustomerId = @CustomerId AND p.StoreId IS NULL THEN 2
                ELSE 1
            END DESC,
            p.MinimumQuantity DESC,
            p.ValidFromUtc DESC,
            p.Id DESC;
        """;

    public static Task<EffectivePriceRow?> ResolveAsync(
        IDbConnection connection,
        Guid vendorProductId,
        int quantity,
        Guid? customerId,
        Guid? storeId,
        DateTime atUtc,
        CancellationToken cancellationToken = default) =>
        connection.QuerySingleOrDefaultAsync<EffectivePriceRow>(new CommandDefinition(
            SelectSql,
            new
            {
                VendorProductId = vendorProductId,
                Quantity = quantity,
                CustomerId = customerId,
                StoreId = storeId,
                AtUtc = atUtc
            }, cancellationToken: cancellationToken));

    public static async Task<IReadOnlyList<EffectivePriceMatch>> ResolveManyAsync(
        IDbConnection connection,
        IReadOnlyCollection<EffectivePriceRequest> requests,
        Guid? customerId,
        Guid? storeId,
        DateTime atUtc,
        CancellationToken cancellationToken = default)
    {
        EffectivePriceRequest[] distinct = requests.Distinct().ToArray();
        if (distinct.Length == 0)
        {
            return [];
        }

        const string sql =
            """
            SELECT
                req.VendorProductId,
                req.Quantity,
                p.Id,
                p.Price,
                p.UnitCost,
                p.MinimumQuantity,
                p.ValidFromUtc,
                p.ValidUntilUtc
            FROM OPENJSON(@Requests)
            WITH (
                VendorProductId uniqueidentifier '$.VendorProductId',
                Quantity int '$.Quantity'
            ) AS req
            CROSS APPLY (
                SELECT TOP 1
                    price.Id,
                    price.Price,
                    price.UnitCost,
                    price.MinimumQuantity,
                    price.ValidFromUtc,
                    price.ValidUntilUtc
                FROM [pricing].VendorPrices AS price
                WHERE price.VendorProductId = req.VendorProductId
                  AND price.IsActive = 1
                  AND price.ValidFromUtc <= @AtUtc
                  AND (price.ValidUntilUtc IS NULL OR price.ValidUntilUtc > @AtUtc)
                  AND price.MinimumQuantity <= req.Quantity
                  AND (
                        (price.CustomerId IS NULL AND price.StoreId IS NULL)
                        OR (@CustomerId IS NOT NULL AND price.CustomerId = @CustomerId AND price.StoreId IS NULL)
                        OR (@StoreId IS NOT NULL AND price.CustomerId = @CustomerId AND price.StoreId = @StoreId)
                      )
                ORDER BY
                    CASE
                        WHEN @StoreId IS NOT NULL AND price.StoreId = @StoreId THEN 3
                        WHEN @CustomerId IS NOT NULL AND price.CustomerId = @CustomerId AND price.StoreId IS NULL THEN 2
                        ELSE 1
                    END DESC,
                    price.MinimumQuantity DESC,
                    price.ValidFromUtc DESC,
                    price.Id DESC
            ) AS p;
            """;

        List<EffectivePriceMatch> rows = (await connection.QueryAsync<EffectivePriceMatch>(new CommandDefinition(
            sql,
            new
            {
                Requests = JsonSerializer.Serialize(distinct),
                CustomerId = customerId,
                StoreId = storeId,
                AtUtc = atUtc
            }, cancellationToken: cancellationToken))).AsList();
        return rows;
    }
}

internal sealed record EffectivePriceRequest(Guid VendorProductId, int Quantity);

internal sealed record EffectivePriceMatch(
    Guid VendorProductId,
    int Quantity,
    Guid Id,
    decimal Price,
    decimal UnitCost,
    int MinimumQuantity,
    DateTime ValidFromUtc,
    DateTime? ValidUntilUtc);
