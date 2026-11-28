using System.Data.Common;
using System.Text.Json;
using Dapper;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetAmazingProductCandidates;

internal sealed record AmazingDiscountCandidate(
    Guid DiscountId,
    string Name,
    DiscountCategory Category,
    decimal Value,
    decimal MaximumDiscountAmount,
    DateTime? EndsAtUtc,
    IReadOnlyList<decimal> TierValues,
    IReadOnlyDictionary<Guid, int> ProductQuantities);

internal static class AmazingProductCandidateLoader
{
    public static async Task<IReadOnlyList<AmazingDiscountCandidate>> LoadAsync(
        DbConnection connection,
        DateTime now,
        Guid customerId,
        IReadOnlyCollection<Guid> customerCategoryIds,
        IReadOnlyCollection<Guid> storeCategoryIds,
        IReadOnlyCollection<string> couponCodes,
        CancellationToken cancellationToken)
    {
        const string sql =
            """
            CREATE TABLE #EligibleDiscounts
            (
                Id uniqueidentifier NOT NULL PRIMARY KEY
            );

            INSERT INTO #EligibleDiscounts (Id)
            SELECT d.Id
            FROM [engagement].Discounts AS d
            WHERE d.IsActive = 1
              AND d.Category IN (N'Product', N'Volume', N'Combo')
              AND (d.StartsAtUtc IS NULL OR d.StartsAtUtc <= @Now)
              AND (d.EndsAtUtc IS NULL OR d.EndsAtUtc >= @Now)
              AND (
                    d.RequiresCode = 0
                    OR EXISTS (
                        SELECT 1
                        FROM OPENJSON(@CouponCodesJson) AS code
                        WHERE UPPER(LTRIM(RTRIM(code.[value]))) = UPPER(LTRIM(RTRIM(d.Code)))
                    )
              )
              AND (
                    NOT EXISTS (
                        SELECT 1
                        FROM [engagement].DiscountCustomers AS dc
                        WHERE dc.DiscountId = d.Id
                    )
                    OR EXISTS (
                        SELECT 1
                        FROM [engagement].DiscountCustomers AS dc
                        WHERE dc.DiscountId = d.Id
                          AND dc.CustomerId = @CustomerId
                    )
              )
              AND (
                    NOT EXISTS (
                        SELECT 1
                        FROM [engagement].DiscountCustomerCategories AS dcc
                        WHERE dcc.DiscountId = d.Id
                    )
                    OR EXISTS (
                        SELECT 1
                        FROM [engagement].DiscountCustomerCategories AS dcc
                        WHERE dcc.DiscountId = d.Id
                          AND EXISTS (
                              SELECT 1
                              FROM OPENJSON(@CustomerCategoryIdsJson) AS category
                              WHERE TRY_CONVERT(uniqueidentifier, category.[value]) = dcc.CustomerCategoryId
                          )
                    )
              )
              AND (
                    NOT EXISTS (
                        SELECT 1
                        FROM [engagement].DiscountStoreCategories AS dsc
                        WHERE dsc.DiscountId = d.Id
                    )
                    OR EXISTS (
                        SELECT 1
                        FROM [engagement].DiscountStoreCategories AS dsc
                        WHERE dsc.DiscountId = d.Id
                          AND EXISTS (
                              SELECT 1
                              FROM OPENJSON(@StoreCategoryIdsJson) AS category
                              WHERE TRY_CONVERT(uniqueidentifier, category.[value]) = dsc.StoreCategoryId
                          )
                    )
              );

            SELECT
                d.Id,
                d.Name,
                d.Category,
                d.Value,
                d.MaximumDiscountAmount,
                d.EndsAtUtc
            FROM [engagement].Discounts AS d
            INNER JOIN #EligibleDiscounts AS eligible ON eligible.Id = d.Id
            ORDER BY d.Priority DESC, d.Id ASC;

            SELECT
                tier.DiscountId,
                tier.Value
            FROM [engagement].DiscountTiers AS tier
            INNER JOIN #EligibleDiscounts AS eligible ON eligible.Id = tier.DiscountId
            ORDER BY tier.DiscountId, tier.MinQuantity, tier.MinAmount, tier.Id;

            SELECT
                product.DiscountId,
                product.ProductId,
                product.Quantity
            FROM [engagement].DiscountProducts AS product
            INNER JOIN #EligibleDiscounts AS eligible ON eligible.Id = product.DiscountId
            ORDER BY product.DiscountId, product.ProductId;
            """;

        var parameters = new
        {
            Now = now,
            CustomerId = customerId,
            CustomerCategoryIdsJson = SerializeIds(customerCategoryIds),
            StoreCategoryIdsJson = SerializeIds(storeCategoryIds),
            CouponCodesJson = JsonSerializer.Serialize(couponCodes)
        };
        var command = new CommandDefinition(sql, parameters, cancellationToken: cancellationToken);
        await using SqlMapper.GridReader grid = await connection.QueryMultipleAsync(command);
        List<DiscountRow> discounts = (await grid.ReadAsync<DiscountRow>()).AsList();
        List<TierRow> tiers = (await grid.ReadAsync<TierRow>()).AsList();
        List<ProductRow> products = (await grid.ReadAsync<ProductRow>()).AsList();

        ILookup<Guid, decimal> tiersByDiscount = tiers.ToLookup(item => item.DiscountId, item => item.Value);
        ILookup<Guid, ProductRow> productsByDiscount = products.ToLookup(item => item.DiscountId);

        return
        [
            .. discounts.Select(discount => new AmazingDiscountCandidate(
                discount.Id,
                discount.Name,
                discount.Category,
                discount.Value,
                discount.MaximumDiscountAmount,
                discount.EndsAtUtc,
                [.. tiersByDiscount[discount.Id]],
                productsByDiscount[discount.Id]
                    .GroupBy(product => product.ProductId)
                    .ToDictionary(
                        group => group.Key,
                        group => Math.Max(0, group.Last().Quantity))))
        ];
    }

    private static string SerializeIds(IEnumerable<Guid> ids) =>
        JsonSerializer.Serialize(ids.Where(id => id != Guid.Empty).Distinct());

    private sealed record DiscountRow(
        Guid Id,
        string Name,
        DiscountCategory Category,
        decimal Value,
        decimal MaximumDiscountAmount,
        DateTime? EndsAtUtc);

    private sealed record TierRow(Guid DiscountId, decimal Value);

    private sealed record ProductRow(Guid DiscountId, Guid ProductId, int Quantity);
}
