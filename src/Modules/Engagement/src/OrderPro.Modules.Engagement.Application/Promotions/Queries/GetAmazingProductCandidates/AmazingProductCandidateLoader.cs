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
    decimal Value,
    string CalculationBasis = "",
    int TierOrder = 0,
    IReadOnlyList<Guid>? ProductIds = null,
    string RewardKind = "",
    Guid TierId = default,
    int? MinDistinctProducts = null,
    int? MaxDistinctProducts = null);

internal sealed record AmazingDiscountCandidate(
    Guid DiscountId,
    string Name,
    DiscountCategory Category,
    PromotionValueKind ValueKind,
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
        CancellationToken cancellationToken) =>
        await LoadAsync(
            connection,
            now,
            customerId,
            customerCategoryIds,
            storeCategoryIds,
            couponCodes,
            vendorId: null,
            cancellationToken);

    public static async Task<IReadOnlyList<AmazingDiscountCandidate>> LoadAsync(
        DbConnection connection,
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
            .. (await connection.QueryAsync<Guid>(
                new CommandDefinition(candidateSql, candidateParameters, cancellationToken: cancellationToken)))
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
                tier.RewardKind,
                tier.MinDistinctProducts,
                tier.MaxDistinctProducts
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

        var command = new CommandDefinition(
            detailSql,
            new { EligibleDiscountIdsJson = JsonSerializer.Serialize(eligibleIds) },
            cancellationToken: cancellationToken);
        await using SqlMapper.GridReader grid = await connection.QueryMultipleAsync(command);
        DiscountSchemeLoadTelemetry.Current?.AddSqlCommands();
        List<DiscountRow> discounts = (await grid.ReadAsync<DiscountRow>()).AsList();
        List<TierRow> tiers = (await grid.ReadAsync<TierRow>()).AsList();
        List<ProductRow> products = (await grid.ReadAsync<ProductRow>()).AsList();
        List<TierProductRow> tierProducts = (await grid.ReadAsync<TierProductRow>()).AsList();

        ILookup<Guid, TierRow> tiersByDiscount = tiers.ToLookup(item => item.DiscountId);
        ILookup<Guid, ProductRow> productsByDiscount = products.ToLookup(item => item.DiscountId);
        ILookup<Guid, Guid> productsByTier = tierProducts.ToLookup(item => item.DiscountTierId, item => item.ProductId);

        var mapped = new List<AmazingDiscountCandidate>(discounts.Count);
        foreach (DiscountRow discount in discounts)
        {
            if (!discount.TryMap(out DiscountCategory category, out PromotionValueKind valueKind))
            {
                continue;
            }

            TierRow[] discountTiers = [.. tiersByDiscount[discount.Id]];
            if (category == DiscountCategory.Volume)
            {
                bool invalidVolume = discountTiers.Length == 0
                    || discountTiers.Any(tier =>
                        !VolumeCalculationBases.TryParse(tier.CalculationBasis, out _)
                        || !VolumeTierRewardKinds.TryParse(tier.RewardKind, out _));
                if (invalidVolume)
                {
                    if (DiscountSchemeLoadTelemetry.Current is { } skipTelemetry)
                    {
                        skipTelemetry.SkippedInvalidVolumeSchemeIds.Add(discount.Id);
                        skipTelemetry.SkippedInvalidVolumeSchemeCount =
                            skipTelemetry.SkippedInvalidVolumeSchemeIds.Count;
                    }

                    continue;
                }
            }

            AmazingDiscountTierCandidate[] tierCandidates =
            [
                .. discountTiers.Select(tier => new AmazingDiscountTierCandidate(
                    tier.MinQuantity,
                    tier.MaxQuantity,
                    tier.MinAmount,
                    tier.Value,
                    tier.CalculationBasis,
                    tier.TierOrder,
                    [.. productsByTier[tier.Id]],
                    tier.RewardKind,
                    tier.Id,
                    tier.MinDistinctProducts,
                    tier.MaxDistinctProducts))
            ];

            ComboDiscountRules? comboRules = null;
            if (discount.ComboRulesJson is not null)
            {
                try
                {
                    comboRules = JsonSerializer.Deserialize<ComboDiscountRules>(discount.ComboRulesJson);
                }
                catch (JsonException)
                {
                    continue;
                }
            }

            mapped.Add(new AmazingDiscountCandidate(
                discount.Id,
                discount.Name,
                category,
                valueKind,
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
                comboRules));
        }

        return mapped;
    }

    private static string SerializeIds(IEnumerable<Guid> ids) =>
        JsonSerializer.Serialize(ids.Where(id => id != Guid.Empty).Distinct());

    private sealed record DiscountRow(
        Guid Id,
        string Name,
        string Category,
        string ValueKind,
        decimal Value,
        decimal MaximumDiscountAmount,
        int MinimumQuantity,
        DateTime? EndsAtUtc,
        string? ComboRulesJson)
    {
        public bool TryMap(out DiscountCategory category, out PromotionValueKind valueKind)
        {
            category = default;
            valueKind = default;
            return Enum.TryParse((Category ?? string.Empty).Trim(), true, out category)
                && Enum.IsDefined(category)
                && Enum.TryParse((ValueKind ?? string.Empty).Trim(), true, out valueKind)
                && Enum.IsDefined(valueKind);
        }
    }

    private sealed record TierRow(
        Guid Id,
        Guid DiscountId,
        decimal? MinQuantity,
        decimal? MaxQuantity,
        decimal MinAmount,
        decimal Value,
        string CalculationBasis,
        int TierOrder,
        string RewardKind,
        int? MinDistinctProducts,
        int? MaxDistinctProducts);

    private sealed record ProductRow(Guid DiscountId, Guid ProductId, int Quantity);

    private sealed record TierProductRow(Guid DiscountTierId, Guid ProductId);
}
