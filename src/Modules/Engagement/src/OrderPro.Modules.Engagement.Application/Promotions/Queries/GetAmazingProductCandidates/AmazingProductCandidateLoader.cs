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
    int? MaxDistinctProducts = null,
    decimal? MinCartons = null,
    decimal? MaxCartons = null,
    byte RewardScope = 0,
    decimal? MaxAmount = null,
    IReadOnlyList<AmazingDiscountTierProductCandidate>? Products = null);

internal sealed record AmazingDiscountTierProductCandidate(
    Guid ProductId,
    int? MinQuantity,
    int? MaxQuantity,
    bool IsRequired);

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
                tier.MinQuantity,
                tier.MaxQuantity,
                tier.MinCartons,
                tier.MaxCartons,
                COALESCE(tier.MinAmount, 0) AS MinAmount,
                tier.MaxAmount,
                CASE tier.RewardKind
                    WHEN N'FixedAmount' THEN tier.FixedAmount
                    WHEN N'Percent' THEN tier.PercentValue
                    ELSE CAST(0 AS decimal(18, 2))
                END AS Value,
                tier.TierOrder,
                tier.RewardKind,
                tier.RewardScope,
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
                tierProduct.ProductId,
                tierProduct.MinQuantity,
                tierProduct.MaxQuantity,
                tierProduct.IsRequired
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
        ILookup<Guid, TierProductRow> productsByTier = tierProducts.ToLookup(item => item.DiscountTierId);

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
                        !VolumeTierRewardKinds.TryParse(tier.RewardKind, out _)
                        || tier.RewardScope is not (0 or 1)
                        || !HasEffectiveCondition(tier, productsByTier[tier.Id]));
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
                    ResolveLegacyBasis(tier),
                    tier.TierOrder,
                    [.. productsByTier[tier.Id].Select(item => item.ProductId)],
                    tier.RewardKind,
                    tier.Id,
                    tier.MinDistinctProducts,
                    tier.MaxDistinctProducts,
                    tier.MinCartons,
                    tier.MaxCartons,
                    tier.RewardScope,
                    tier.MaxAmount,
                    [.. productsByTier[tier.Id].Select(item => new AmazingDiscountTierProductCandidate(
                        item.ProductId,
                        item.MinQuantity,
                        item.MaxQuantity,
                        item.IsRequired))]))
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

    private static bool HasEffectiveCondition(TierRow tier, IEnumerable<TierProductRow> products)
    {
        TierProductRow[] rows = [.. products];
        return rows.Length > 0 && (
            tier.MinQuantity is not null
            || tier.MaxQuantity is not null
            || tier.MinCartons is not null
            || tier.MaxCartons is not null
            || tier.MinAmount > 0
            || tier.MaxAmount is > 0
            || tier.MinDistinctProducts is not null
            || tier.MaxDistinctProducts is not null
            || rows.Any(item => item.IsRequired || item.MinQuantity is not null || item.MaxQuantity is not null));
    }

    private static string ResolveLegacyBasis(TierRow tier)
    {
        if (tier.MinCartons is not null || tier.MaxCartons is not null)
        {
            return "Carton";
        }

        if (tier.MinAmount > 0)
        {
            return "Amount";
        }

        if (tier.MinQuantity is not null || tier.MaxQuantity is not null)
        {
            return "Unit";
        }

        return "None";
    }

#pragma warning disable S3459
    private sealed class TierRow
    {
        public Guid Id { get; set; }
        public Guid DiscountId { get; set; }
        public int? MinQuantity { get; set; }
        public int? MaxQuantity { get; set; }
        public decimal? MinCartons { get; set; }
        public decimal? MaxCartons { get; set; }
        public decimal MinAmount { get; set; }
        public decimal? MaxAmount { get; set; }
        public decimal Value { get; set; }
        public int TierOrder { get; set; }
        public string RewardKind { get; set; } = "";
        public byte RewardScope { get; set; }
        public int? MinDistinctProducts { get; set; }
        public int? MaxDistinctProducts { get; set; }
    }
#pragma warning restore S3459

    private sealed record ProductRow(Guid DiscountId, Guid ProductId, int Quantity);

#pragma warning disable S3459
    private sealed class TierProductRow
    {
        public Guid DiscountTierId { get; set; }
        public Guid ProductId { get; set; }
        public int? MinQuantity { get; set; }
        public int? MaxQuantity { get; set; }
        public bool IsRequired { get; set; }
    }
#pragma warning restore S3459
}
