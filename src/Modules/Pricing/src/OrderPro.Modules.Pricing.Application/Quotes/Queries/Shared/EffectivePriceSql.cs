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
    internal static readonly string SelectSql = BuildSelectSql();

    internal static readonly string ManySql = BuildManySql();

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

        List<EffectivePriceMatch> rows = (await connection.QueryAsync<EffectivePriceMatch>(new CommandDefinition(
            ManySql,
            new
            {
                Requests = JsonSerializer.Serialize(distinct),
                CustomerId = customerId,
                StoreId = storeId,
                AtUtc = atUtc
            }, cancellationToken: cancellationToken))).AsList();
        return rows;
    }

    private static string BuildSelectSql() =>
        $"""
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
        {FilterAndOrder("p", "@Quantity")}
        """;

    private static string BuildManySql() =>
        $"""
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
            {FilterAndOrder("price", "req.Quantity")}
        ) AS p;
        """;

    /// <summary>
    /// Shared winner rules: active window, quantity tier, store then customer then public,
    /// then MinimumQuantity DESC, ValidFromUtc DESC, Id DESC.
    /// </summary>
    private static string FilterAndOrder(string alias, string quantityExpression) =>
        $"""
          AND {alias}.IsActive = 1
          AND {alias}.ValidFromUtc <= @AtUtc
          AND ({alias}.ValidUntilUtc IS NULL OR {alias}.ValidUntilUtc > @AtUtc)
          AND {alias}.MinimumQuantity <= {quantityExpression}
          AND (
                ({alias}.CustomerId IS NULL AND {alias}.StoreId IS NULL)
                OR (@CustomerId IS NOT NULL AND {alias}.CustomerId = @CustomerId AND {alias}.StoreId IS NULL)
                OR (@StoreId IS NOT NULL AND {alias}.CustomerId = @CustomerId AND {alias}.StoreId = @StoreId)
              )
        ORDER BY
            CASE
                WHEN @StoreId IS NOT NULL AND {alias}.StoreId = @StoreId THEN 3
                WHEN @CustomerId IS NOT NULL AND {alias}.CustomerId = @CustomerId AND {alias}.StoreId IS NULL THEN 2
                ELSE 1
            END DESC,
            {alias}.MinimumQuantity DESC,
            {alias}.ValidFromUtc DESC,
            {alias}.Id DESC
        """;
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
