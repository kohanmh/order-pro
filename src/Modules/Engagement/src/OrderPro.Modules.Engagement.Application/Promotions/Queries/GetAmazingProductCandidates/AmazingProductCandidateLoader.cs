using System.Data.Common;
using System.Text.Json;
using Dapper;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetAmazingProductCandidates;

internal sealed record AmazingDiscountTierCandidate(
    decimal? MinQuantity,
    decimal? MaxQuantity,
    decimal MinAmount,
    decimal Value);

internal sealed record AmazingDiscountCandidate(
    Guid DiscountId,
    string Name,
    DiscountCategory Category,
    PromotionValueKind ValueKind,
    DiscountQuantityUnit QuantityUnit,
    decimal Value,
    decimal MaximumDiscountAmount,
    DateTime? EndsAtUtc,
    int MinimumQuantity,
    IReadOnlyList<decimal> TierValues,
    IReadOnlyList<AmazingDiscountTierCandidate> Tiers,
    IReadOnlyDictionary<Guid, int> ProductQuantities,
    ComboDiscountRules? ComboRules = null);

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
        Guid[] runningIds = [.. await connection.QueryAsync<Guid>(
            new CommandDefinition(
                """
                SELECT d.Id
                FROM [engagement].Discounts AS d
                WHERE d.IsActive = 1
                  AND d.Category IN (N'Product', N'Volume', N'Combo')
                  AND (d.StartsAtUtc IS NULL OR d.StartsAtUtc <= @Now)
                  AND (d.EndsAtUtc IS NULL OR d.EndsAtUtc >= @Now);
                """,
                new { Now = now },
                cancellationToken: cancellationToken))];
        IReadOnlyDictionary<Guid, bool> audience =
            await DiscountSchemeLoader.LoadCustomerAudienceAsync(
                connection, customerId, runningIds, cancellationToken);
        Guid[] restrictedDiscountIds = [.. audience.Keys];
        Guid[] matchedDiscountIds = [.. audience.Where(pair => pair.Value).Select(pair => pair.Key)];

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
                    d.Id NOT IN (SELECT Id FROM OPENJSON(@RestrictedDiscountIdsJson) WITH (Id uniqueidentifier '$'))
                    OR d.Id IN (SELECT Id FROM OPENJSON(@MatchedDiscountIdsJson) WITH (Id uniqueidentifier '$'))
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
                d.ValueKind,
                d.QuantityUnit,
                d.Value,
                d.MaximumDiscountAmount,
                d.MinimumQuantity,
                d.EndsAtUtc,
                d.ComboRulesJson
            FROM [engagement].Discounts AS d
            INNER JOIN #EligibleDiscounts AS eligible ON eligible.Id = d.Id
            ORDER BY d.Priority DESC, d.Id ASC;

            SELECT
                tier.DiscountId,
                tier.ThresholdFrom AS MinQuantity,
                tier.ThresholdTo AS MaxQuantity,
                CAST(0 AS decimal(18, 2)) AS MinAmount,
                CASE tier.RewardKind
                    WHEN N'FixedAmount' THEN tier.FixedAmount
                    WHEN N'Percent' THEN tier.PercentValue
                    ELSE CAST(0 AS decimal(18, 2))
                END AS Value
            FROM [engagement].DiscountTiers AS tier
            INNER JOIN #EligibleDiscounts AS eligible ON eligible.Id = tier.DiscountId
            ORDER BY tier.DiscountId, tier.ThresholdFrom, tier.Id;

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
            RestrictedDiscountIdsJson = SerializeIds(restrictedDiscountIds),
            MatchedDiscountIdsJson = SerializeIds(matchedDiscountIds),
            CustomerCategoryIdsJson = SerializeIds(customerCategoryIds),
            StoreCategoryIdsJson = SerializeIds(storeCategoryIds),
            CouponCodesJson = JsonSerializer.Serialize(couponCodes)
        };
        var command = new CommandDefinition(sql, parameters, cancellationToken: cancellationToken);
        await using SqlMapper.GridReader grid = await connection.QueryMultipleAsync(command);
        List<DiscountRow> discounts = (await grid.ReadAsync<DiscountRow>()).AsList();
        List<TierRow> tiers = (await grid.ReadAsync<TierRow>()).AsList();
        List<ProductRow> products = (await grid.ReadAsync<ProductRow>()).AsList();

        ILookup<Guid, TierRow> tiersByDiscount = tiers.ToLookup(item => item.DiscountId);
        ILookup<Guid, ProductRow> productsByDiscount = products.ToLookup(item => item.DiscountId);

        return
        [
            .. discounts.Select(discount =>
            {
                AmazingDiscountTierCandidate[] tierCandidates =
                [
                    .. tiersByDiscount[discount.Id].Select(tier => new AmazingDiscountTierCandidate(
                        tier.MinQuantity,
                        tier.MaxQuantity,
                        tier.MinAmount,
                        tier.Value))
                ];
                return new AmazingDiscountCandidate(
                    discount.Id,
                    discount.Name,
                    discount.Category,
                    discount.ValueKind,
                    discount.QuantityUnit,
                    discount.Value,
                    discount.MaximumDiscountAmount,
                    discount.EndsAtUtc,
                    discount.MinimumQuantity,
                    [.. tierCandidates.Select(tier => tier.Value)],
                    tierCandidates,
                    productsByDiscount[discount.Id]
                        .GroupBy(product => product.ProductId)
                        .ToDictionary(
                            group => group.Key,
                            group => Math.Max(0, group.Last().Quantity)),
                    discount.ComboRulesJson is null
                        ? null
                        : JsonSerializer.Deserialize<ComboDiscountRules>(discount.ComboRulesJson));
            })
        ];
    }

    private static string SerializeIds(IEnumerable<Guid> ids) =>
        JsonSerializer.Serialize(ids.Where(id => id != Guid.Empty).Distinct());

    private sealed record DiscountRow(
        Guid Id,
        string Name,
        DiscountCategory Category,
        PromotionValueKind ValueKind,
        DiscountQuantityUnit QuantityUnit,
        decimal Value,
        decimal MaximumDiscountAmount,
        int MinimumQuantity,
        DateTime? EndsAtUtc,
        string? ComboRulesJson);

    private sealed record TierRow(
        Guid DiscountId,
        decimal? MinQuantity,
        decimal? MaxQuantity,
        decimal MinAmount,
        decimal Value);

    private sealed record ProductRow(Guid DiscountId, Guid ProductId, int Quantity);
}
