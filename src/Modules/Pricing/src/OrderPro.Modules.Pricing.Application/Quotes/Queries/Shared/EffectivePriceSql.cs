using System.Data;
using Dapper;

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
    internal const string Select =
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
        DateTime atUtc) =>
        connection.QuerySingleOrDefaultAsync<EffectivePriceRow>(
            Select,
            new
            {
                VendorProductId = vendorProductId,
                Quantity = quantity,
                CustomerId = customerId,
                StoreId = storeId,
                AtUtc = atUtc
            });
}
