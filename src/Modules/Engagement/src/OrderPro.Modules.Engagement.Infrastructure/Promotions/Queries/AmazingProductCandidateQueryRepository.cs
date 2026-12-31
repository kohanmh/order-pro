using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetAmazingProductCandidates;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Infrastructure.Promotions.Queries;
internal sealed class AmazingProductCandidateQueryRepository(IDapperQueryExecutor<EngagementQueryModule> executor) : IAmazingProductCandidateQueryRepository
{
    public async Task<IReadOnlyList<AmazingDiscountCandidate>> LoadAsync(
        DateTime now,
        Guid customerId,
        IReadOnlyCollection<Guid> customerCategoryIds,
        IReadOnlyCollection<Guid> storeCategoryIds,
        IReadOnlyCollection<string> couponCodes,
        CancellationToken cancellationToken) =>
        await LoadAsync(
            now,
            customerId,
            customerCategoryIds,
            storeCategoryIds,
            couponCodes,
            vendorId: null,
            cancellationToken);

    public async Task<IReadOnlyList<AmazingDiscountCandidate>> LoadAsync(
        DateTime now,
        Guid customerId,
        IReadOnlyCollection<Guid> customerCategoryIds,
        IReadOnlyCollection<Guid> storeCategoryIds,
        IReadOnlyCollection<string> couponCodes,
        Guid? vendorId,
        CancellationToken cancellationToken)
    {
        DiscountSchemeLoadTelemetry.Begin();

        const string candidateSql =
            """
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
              )
              AND (
                    @HasVendor = 0
                    OR NOT EXISTS (
                        SELECT 1
                        FROM [engagement].DiscountVendors AS vendor
                        WHERE vendor.DiscountId = d.Id
                    )
                    OR EXISTS (
                        SELECT 1
                        FROM [engagement].DiscountVendors AS vendor
                        WHERE vendor.DiscountId = d.Id
                          AND vendor.VendorId = @VendorId
                    )
              )
              AND (
                    (
                        @HasCustomer = 0
                        AND NOT EXISTS (
                            SELECT 1
                            FROM [engagement].DiscountCustomers AS dc
                            WHERE dc.DiscountId = d.Id
                        )
                    )
                    OR (
                        @HasCustomer = 1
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
                    )
              );
            """;

        Guid vendor = vendorId is Guid id && id != Guid.Empty ? id : Guid.Empty;
        Guid customer = customerId != Guid.Empty ? customerId : Guid.Empty;
        var candidateParameters = new
        {
            Now = now,
            CustomerId = customer,
            HasCustomer = customer == Guid.Empty ? 0 : 1,
            CustomerCategoryIdsJson = SerializeIds(customerCategoryIds),
            StoreCategoryIdsJson = SerializeIds(storeCategoryIds),
            CouponCodesJson = JsonSerializer.Serialize(couponCodes),
            HasVendor = vendor == Guid.Empty ? 0 : 1,
            VendorId = vendor
        };
        Guid[] candidateIds =
        [
            .. (await executor.QueryAsync<Guid>(QueryConsistency.Strong, "engagement.Amazing.Ids", candidateSql, candidateParameters, cancellationToken))
                .Where(id => id != Guid.Empty)
                .Distinct()
        ];
        DiscountSchemeLoadTelemetry.Current?.AddSqlCommands();
        if (DiscountSchemeLoadTelemetry.Current is { } candidateTelemetry)
        {
            candidateTelemetry.CandidateDiscountCount = candidateIds.Length;
        }

        if (candidateIds.Length == 0)
        {
            return [];
        }

        // Customer membership is already applied in the candidate SQL. A second
        // DiscountCustomers aggregate would re-read other customers' rows.
        Guid[] eligibleIds = candidateIds;
        if (DiscountSchemeLoadTelemetry.Current is { } audienceTelemetry)
        {
            audienceTelemetry.AudienceMatchedCount = eligibleIds.Length;
        }

        if (eligibleIds.Length == 0)
        {
            return [];
        }

        const string detailSql =
            """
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
            WHERE d.Id IN (
                SELECT TRY_CONVERT(uniqueidentifier, [value])
                FROM OPENJSON(@EligibleDiscountIdsJson)
            )
            ORDER BY d.Priority DESC, d.Id ASC;

            SELECT
                tier.Id,
                tier.DiscountId,
                tier.ThresholdFrom AS MinQuantity,
                tier.ThresholdTo AS MaxQuantity,
                CAST(0 AS decimal(18, 2)) AS MinAmount,
                CASE tier.RewardKind
                    WHEN N'FixedAmount' THEN tier.FixedAmount
                    WHEN N'Percent' THEN tier.PercentValue
                    ELSE CAST(0 AS decimal(18, 2))
                END AS Value,
                tier.CalculationBasis,
                tier.TierOrder,
                tier.RewardKind
            FROM [engagement].DiscountTiers AS tier
            WHERE tier.DiscountId IN (
                SELECT TRY_CONVERT(uniqueidentifier, [value])
                FROM OPENJSON(@EligibleDiscountIdsJson)
            )
            ORDER BY tier.DiscountId, tier.TierOrder, tier.Id;

            SELECT
                product.DiscountId,
                product.ProductId,
                product.Quantity
            FROM [engagement].DiscountProducts AS product
            INNER JOIN [engagement].Discounts AS d ON d.Id = product.DiscountId
            WHERE product.DiscountId IN (
                SELECT TRY_CONVERT(uniqueidentifier, [value])
                FROM OPENJSON(@EligibleDiscountIdsJson)
            )
              AND d.Category <> N'Volume'
            UNION ALL
            SELECT
                tier.DiscountId,
                tierProduct.ProductId,
                0 AS Quantity
            FROM [engagement].DiscountTierProducts AS tierProduct
            INNER JOIN [engagement].DiscountTiers AS tier ON tier.Id = tierProduct.DiscountTierId
            WHERE tier.DiscountId IN (
                SELECT TRY_CONVERT(uniqueidentifier, [value])
                FROM OPENJSON(@EligibleDiscountIdsJson)
            )
            ORDER BY DiscountId, ProductId;

            SELECT
                tierProduct.DiscountTierId,
                tierProduct.ProductId
            FROM [engagement].DiscountTierProducts AS tierProduct
            INNER JOIN [engagement].DiscountTiers AS tier ON tier.Id = tierProduct.DiscountTierId
            WHERE tier.DiscountId IN (
                SELECT TRY_CONVERT(uniqueidentifier, [value])
                FROM OPENJSON(@EligibleDiscountIdsJson)
            );
            """;

        QueryResultSet<(((IReadOnlyList<DiscountRow> First, IReadOnlyList<TierRow> Next) First, IReadOnlyList<ProductRow> Next) First, IReadOnlyList<TierProductRow> Next)> mapping = QueryResultSet.Read<DiscountRow>()
            .Then(QueryResultSet.Read<TierRow>())
            .Then(QueryResultSet.Read<ProductRow>())
            .Then(QueryResultSet.Read<TierProductRow>());
        (((IReadOnlyList<DiscountRow> discounts, IReadOnlyList<TierRow> tiers), IReadOnlyList<ProductRow> products), IReadOnlyList<TierProductRow> tierProducts)
            = await executor.QueryBatchAsync(QueryConsistency.Strong, "engagement.Amazing.Detail", detailSql,
                new { EligibleDiscountIdsJson = JsonSerializer.Serialize(eligibleIds) }, mapping, cancellationToken);
        DiscountSchemeLoadTelemetry.Current?.AddSqlCommands();

        ILookup<Guid, TierRow> tiersByDiscount = tiers.ToLookup(item => item.DiscountId);
        ILookup<Guid, ProductRow> productsByDiscount = products.ToLookup(item => item.DiscountId);
        ILookup<Guid, Guid> productsByTier = tierProducts.ToLookup(item => item.DiscountTierId, item => item.ProductId);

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
                        tier.Value,
                        tier.CalculationBasis,
                        tier.TierOrder,
                        [.. productsByTier[tier.Id]],
                        tier.RewardKind))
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
        Guid Id,
        Guid DiscountId,
        decimal? MinQuantity,
        decimal? MaxQuantity,
        decimal MinAmount,
        decimal Value,
        string CalculationBasis,
        int TierOrder,
        string RewardKind);

    private sealed record ProductRow(Guid DiscountId, Guid ProductId, int Quantity);

    private sealed record TierProductRow(Guid DiscountTierId, Guid ProductId);
}
