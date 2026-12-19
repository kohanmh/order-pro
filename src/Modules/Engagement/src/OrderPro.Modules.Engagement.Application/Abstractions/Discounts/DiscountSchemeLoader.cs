using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;
using System.Collections.Concurrent;
using System.Data.Common;
using System.Text.Json;
using Dapper;
using OrderPro.Modules.Engagement.Application.Abstractions.Targeting;

namespace OrderPro.Modules.Engagement.Application.Abstractions.Discounts;

/// <summary>Cart scope used to pre-filter discount schemes before detail load.</summary>
internal sealed record DiscountSchemeScope(
    IReadOnlyCollection<Guid> ProductIds,
    IReadOnlyCollection<Guid> CategoryIds,
    Guid? CustomerId,
    IReadOnlyCollection<Guid> CustomerCategoryIds,
    IReadOnlyCollection<Guid> StoreCategoryIds,
    IReadOnlyCollection<Guid> VendorIds,
    bool FilterAudienceCategories = false);

internal static class DiscountSchemeLoader
{
    private const int InClauseBatchSize = 2000;
    private static readonly TimeSpan AudienceCacheTtl = TimeSpan.FromMinutes(2);
    private static readonly ConcurrentDictionary<Guid, AudienceCacheEntry> AudienceCache = new();
    private static readonly SemaphoreSlim AudienceScanGate = new(1, 1);
    private static long audienceCacheVersion;

    public const string DiscountColumns =
        """
        d.Id, d.Name,
        d.Code,
        d.RequiresCode,
        d.Category, 
        d.ValueKind,
        d.Value,
        d.MinimumCartAmount,
        d.MaximumDiscountAmount,
        d.PaymentMethodId,
        d.QuantityUnit,
        d.MinimumQuantity,
        d.IsExclusive,
        d.IsActive,
        d.StartsAtUtc,
        d.EndsAtUtc,
        d.Priority,
        d.UsageLimit,
        d.UsageCount,
        d.ReservedUsageCount,
        d.MaximumDiscountedQuantity,
        d.DiscountedQuantity,
        d.ReservedDiscountedQuantity,
        d.OutsourceId,
        d.OutsourceProductDiscountGroupId,
        d.ImagePath,
        d.CreatedAtUtc,
        d.RowVersion, d.ComboRulesJson
        """;

    public static Discount Rehydrate(DiscountDataRow row, IReadOnlyList<DiscountTier> tiers) =>
        Discount.Rehydrate(
            row.Id, row.Name, row.Code, row.RequiresCode, row.Category, row.ReadValueKind(), row.Value,
            row.MinimumCartAmount, row.MaximumDiscountAmount, row.PaymentMethodId, row.ReadQuantityUnit(),
            row.MinimumQuantity, row.IsExclusive, row.IsActive, row.StartsAtUtc, row.EndsAtUtc,
            row.Priority, row.UsageLimit, row.UsageCount, row.ReservedUsageCount,
            row.MaximumDiscountedQuantity, row.DiscountedQuantity, row.ReservedDiscountedQuantity, tiers,
            row.ComboRulesJson is { } json ? JsonSerializer.Deserialize<ComboDiscountRules>(json) : null,
            row.ImagePath);

    public static DiscountTier RehydrateTier(DiscountTierDataRow row) =>
        RehydrateTier(row, [], []);

    private static DiscountTier RehydrateTier(
        DiscountTierDataRow row,
        IReadOnlyList<DiscountTierGiftOptionDataRow> options,
        IReadOnlyList<DiscountTierGiftItemDataRow> items)
    {
        DiscountTierGiftOption[] gifts =
        [
            .. options.Where(option => option.TierId == row.Id).Select(option =>
                DiscountTierGiftOption.Rehydrate(
                    option.Id,
                    option.TierId,
                    option.SortOrder,
                    items.Where(item => item.OptionId == option.Id)
                        .Select(item => DiscountTierGiftOptionItem.Rehydrate(
                            item.Id,
                            item.OptionId,
                            item.ProductId,
                            item.Quantity,
                            item.Unit))
                        .ToArray()))
        ];
        return DiscountTier.Rehydrate(
            row.Id,
            row.DiscountId,
            row.ThresholdFrom,
            row.ThresholdTo,
            VolumeTierRewardKinds.TryParse(row.RewardKind, out VolumeTierRewardKind kind)
                ? kind
                : VolumeTierRewardKind.Percent,
            row.PercentValue,
            row.FixedAmount,
            gifts);
    }

    public static async Task<IReadOnlyList<DiscountCandidate>> LoadRunningAsync(
        DbConnection connection,
        DateTime now,
        bool excludeRequiresCode,
        DiscountSchemeScope? scope = null,
        CancellationToken cancellationToken = default)
    {
        DiscountSchemeScope effectiveScope = scope ?? EmptyScope;
        Guid[] candidateIds = await LoadScopedCandidateIdsAsync(
            connection, now, excludeRequiresCode, effectiveScope, cancellationToken);
        if (candidateIds.Length == 0)
        {
            return [];
        }

        const string scopedSql =
            """
            SELECT d.Id, d.Name, d.Code, d.RequiresCode, d.Category, d.ValueKind, d.Value,
                   d.MinimumCartAmount, d.MaximumDiscountAmount, d.PaymentMethodId, d.QuantityUnit,
                   d.MinimumQuantity, d.IsExclusive, d.IsActive, d.StartsAtUtc, d.EndsAtUtc, d.Priority,
                   d.UsageLimit, d.UsageCount, d.ReservedUsageCount, d.MaximumDiscountedQuantity,
                   d.DiscountedQuantity, d.ReservedDiscountedQuantity,
                   d.OutsourceId, d.OutsourceProductDiscountGroupId, d.CreatedAtUtc, d.RowVersion, d.ComboRulesJson, d.ImagePath
            FROM [engagement].Discounts AS d
            WHERE d.Id IN @Ids
            ORDER BY d.Priority DESC, d.Id ASC;
            """;

        List<DiscountDataRow> scopedRows = (await connection.QueryAsync<DiscountDataRow>(
            new CommandDefinition(
                scopedSql,
                new { Ids = candidateIds },
                cancellationToken: cancellationToken))).AsList();
        return await AttachCandidatesAsync(
            connection,
            scopedRows,
            effectiveScope.CustomerId,
            cancellationToken);
    }

    public static async Task<DiscountCandidate?> LoadByIdAsync(
        DbConnection connection,
        Guid discountId,
        Guid? customerId = null,
        CancellationToken cancellationToken = default)
    {
        if (discountId == Guid.Empty)
        {
            return null;
        }

        const string sql =
            """
            SELECT d.Id, d.Name, d.Code, d.RequiresCode, d.Category, d.ValueKind, d.Value,
                   d.MinimumCartAmount, d.MaximumDiscountAmount, d.PaymentMethodId, d.QuantityUnit,
                   d.MinimumQuantity, d.IsExclusive, d.IsActive, d.StartsAtUtc, d.EndsAtUtc, d.Priority,
                   d.UsageLimit, d.UsageCount, d.ReservedUsageCount, d.MaximumDiscountedQuantity,
                   d.DiscountedQuantity, d.ReservedDiscountedQuantity,
                   d.OutsourceId, d.OutsourceProductDiscountGroupId, d.CreatedAtUtc, d.RowVersion, d.ComboRulesJson, d.ImagePath
            FROM [engagement].Discounts AS d
            WHERE d.Id = @DiscountId;
            """;

        DiscountDataRow? row = await connection.QuerySingleOrDefaultAsync<DiscountDataRow>(
            new CommandDefinition(
                sql,
                new { DiscountId = discountId },
                cancellationToken: cancellationToken));
        if (row is null)
        {
            return null;
        }

        IReadOnlyList<DiscountCandidate> attached =
            await AttachCandidatesAsync(connection, [row], customerId, cancellationToken);
        return attached.Count > 0 ? attached[0] : null;
    }

    public static void InvalidateAudienceCache()
    {
        Interlocked.Increment(ref audienceCacheVersion);
        AudienceCache.Clear();
    }

    /// <summary>
    /// Pre-filter on the small targeting tables first. DiscountCustomers is
    /// evaluated in one grouped pass and never returned as a full audience.
    /// Stage has no DiscountId index, so correlated EXISTS against 244M rows
    /// times out; a single grouped scan is the available access path.
    /// </summary>
    internal static async Task<Guid[]> LoadScopedCandidateIdsAsync(
        DbConnection connection,
        DateTime now,
        bool excludeRequiresCode,
        DiscountSchemeScope scope,
        CancellationToken cancellationToken)
    {
        Guid[] productIds = DistinctIds(scope.ProductIds);
        Guid[] categoryIds = DistinctIds(scope.CategoryIds);
        Guid[] customerCategoryIds = DistinctIds(scope.CustomerCategoryIds);
        Guid[] storeCategoryIds = DistinctIds(scope.StoreCategoryIds);
        Guid[] vendorIds = DistinctIds(scope.VendorIds);

        const string sql =
            """
            SELECT d.Id
            FROM [engagement].Discounts AS d
            WHERE d.IsActive = 1
              AND (@ExcludeRequiresCode = 0 OR d.RequiresCode = 0)
              AND (d.StartsAtUtc IS NULL OR d.StartsAtUtc <= @Now)
              AND (d.EndsAtUtc IS NULL OR d.EndsAtUtc >= @Now)
              AND (@HasProductScope = 0
                   OR NOT EXISTS (SELECT 1 FROM [engagement].DiscountProducts AS t WHERE t.DiscountId = d.Id)
                   OR EXISTS (SELECT 1 FROM [engagement].DiscountProducts AS t
                              WHERE t.DiscountId = d.Id
                                AND t.ProductId IN (SELECT Id FROM OPENJSON(@ProductIdsJson) WITH (Id uniqueidentifier '$'))))
              AND (@HasCategoryScope = 0
                   OR NOT EXISTS (SELECT 1 FROM [engagement].DiscountCatalogCategories AS t WHERE t.DiscountId = d.Id)
                   OR EXISTS (SELECT 1 FROM [engagement].DiscountCatalogCategories AS t
                              WHERE t.DiscountId = d.Id
                                AND t.CategoryId IN (SELECT Id FROM OPENJSON(@CategoryIdsJson) WITH (Id uniqueidentifier '$'))))
              AND (@FilterAudienceCategories = 0
                   OR NOT EXISTS (SELECT 1 FROM [engagement].DiscountCustomerCategories AS t WHERE t.DiscountId = d.Id)
                   OR EXISTS (SELECT 1 FROM [engagement].DiscountCustomerCategories AS t
                              WHERE t.DiscountId = d.Id
                                AND t.CustomerCategoryId IN (SELECT Id FROM OPENJSON(@CustomerCategoryIdsJson) WITH (Id uniqueidentifier '$'))))
              AND (@FilterAudienceCategories = 0
                   OR NOT EXISTS (SELECT 1 FROM [engagement].DiscountStoreCategories AS t WHERE t.DiscountId = d.Id)
                   OR EXISTS (SELECT 1 FROM [engagement].DiscountStoreCategories AS t
                              WHERE t.DiscountId = d.Id
                                AND t.StoreCategoryId IN (SELECT Id FROM OPENJSON(@StoreCategoryIdsJson) WITH (Id uniqueidentifier '$'))))
              AND (@HasVendorScope = 0
                   OR NOT EXISTS (SELECT 1 FROM [engagement].DiscountVendors AS t WHERE t.DiscountId = d.Id)
                   OR EXISTS (SELECT 1 FROM [engagement].DiscountVendors AS t
                              WHERE t.DiscountId = d.Id
                                AND t.VendorId IN (SELECT Id FROM OPENJSON(@VendorIdsJson) WITH (Id uniqueidentifier '$'))))
            ORDER BY d.Priority DESC, d.Id ASC;
            """;

        Guid[] narrowed = (await connection.QueryAsync<Guid>(
            new CommandDefinition(
                sql,
                new
                {
                    Now = now,
                    ExcludeRequiresCode = excludeRequiresCode ? 1 : 0,
                    HasProductScope = productIds.Length > 0 ? 1 : 0,
                    HasCategoryScope = categoryIds.Length > 0 ? 1 : 0,
                    HasVendorScope = vendorIds.Length > 0 ? 1 : 0,
                    FilterAudienceCategories = scope.FilterAudienceCategories ? 1 : 0,
                    ProductIdsJson = JsonSerializer.Serialize(productIds),
                    CategoryIdsJson = JsonSerializer.Serialize(categoryIds),
                    CustomerCategoryIdsJson = JsonSerializer.Serialize(customerCategoryIds),
                    StoreCategoryIdsJson = JsonSerializer.Serialize(storeCategoryIds),
                    VendorIdsJson = JsonSerializer.Serialize(vendorIds)
                },
                cancellationToken: cancellationToken))).ToArray();
        if (narrowed.Length == 0)
        {
            return [];
        }

        IReadOnlyDictionary<Guid, bool> audience =
            await LoadCustomerAudienceAsync(connection, scope.CustomerId, cancellationToken);
        return
        [
            .. narrowed.Where(id =>
                !audience.TryGetValue(id, out bool matched)
                || matched)
        ];
    }

    internal static async Task<IReadOnlyDictionary<Guid, bool>> LoadCustomerAudienceAsync(
        DbConnection connection,
        Guid? customerId,
        CancellationToken cancellationToken)
    {
        Guid cacheKey = customerId ?? Guid.Empty;
        if (TryReadAudienceCache(cacheKey, out IReadOnlyDictionary<Guid, bool> cached))
        {
            return cached;
        }

        await AudienceScanGate.WaitAsync(cancellationToken);
        try
        {
            if (TryReadAudienceCache(cacheKey, out cached))
            {
                return cached;
            }

            const string sql =
                """
                SELECT dc.DiscountId,
                       CAST(MAX(CASE WHEN @CustomerId IS NOT NULL AND dc.CustomerId = @CustomerId THEN 1 ELSE 0 END) AS bit) AS Matched
                FROM [engagement].DiscountCustomers AS dc
                GROUP BY dc.DiscountId;
                """;
            Dictionary<Guid, bool> matched = [];
            foreach (AudienceMatchRow row in await connection.QueryAsync<AudienceMatchRow>(
                new CommandDefinition(
                    sql,
                    new { CustomerId = customerId },
                    commandTimeout: 180,
                    cancellationToken: cancellationToken)))
            {
                matched[row.DiscountId] = row.Matched;
            }

            long version = Interlocked.Read(ref audienceCacheVersion);
            AudienceCache[cacheKey] = new AudienceCacheEntry(version, DateTime.UtcNow.Add(AudienceCacheTtl), matched);
            return matched;
        }
        finally
        {
            AudienceScanGate.Release();
        }
    }

    private static bool TryReadAudienceCache(
        Guid cacheKey,
        out IReadOnlyDictionary<Guid, bool> matched)
    {
        long version = Interlocked.Read(ref audienceCacheVersion);
        if (AudienceCache.TryGetValue(cacheKey, out AudienceCacheEntry? cached)
            && cached.Version == version
            && cached.ExpiresAtUtc > DateTime.UtcNow)
        {
            matched = cached.MatchedByDiscount;
            return true;
        }

        matched = new Dictionary<Guid, bool>();
        return false;
    }

    public static async Task<IReadOnlyList<DiscountCandidate>> AttachCandidatesAsync(
        DbConnection connection,
        IReadOnlyList<DiscountDataRow> rows,
        CancellationToken cancellationToken = default) =>
        await AttachCandidatesAsync(connection, rows, customerId: null, cancellationToken);

    public static async Task<IReadOnlyList<DiscountCandidate>> AttachCandidatesAsync(
        DbConnection connection,
        IReadOnlyList<DiscountDataRow> rows,
        Guid? customerId,
        CancellationToken cancellationToken = default)
    {
        if (rows.Count == 0)
        {
            return [];
        }

        Guid[] discountIds = [.. rows.Select(x => x.Id)];
        List<DiscountTierDataRow> tierRows = await LoadTiersAsync(connection, discountIds, cancellationToken);
        List<DiscountTierGiftOptionDataRow> optionRows = await QueryBatchesAsync<DiscountTierGiftOptionDataRow>(
            connection,
            """
            SELECT o.Id, o.TierId, o.SortOrder
            FROM [engagement].DiscountTierGiftOptions AS o
            INNER JOIN [engagement].DiscountTiers AS t ON t.Id = o.TierId
            WHERE t.DiscountId IN @Ids
            ORDER BY o.SortOrder, o.Id
            """,
            discountIds,
            cancellationToken);
        List<DiscountTierGiftItemDataRow> itemRows = await QueryBatchesAsync<DiscountTierGiftItemDataRow>(
            connection,
            """
            SELECT i.Id, i.OptionId, i.ProductId, i.Quantity, i.Unit
            FROM [engagement].DiscountTierGiftOptionItems AS i
            INNER JOIN [engagement].DiscountTierGiftOptions AS o ON o.Id = i.OptionId
            INNER JOIN [engagement].DiscountTiers AS t ON t.Id = o.TierId
            WHERE t.DiscountId IN @Ids
            ORDER BY i.Id
            """,
            discountIds,
            cancellationToken);
        ILookup<Guid, DiscountTier> tiers = tierRows.ToLookup(
            x => x.DiscountId,
            row => RehydrateTier(row, optionRows, itemRows));
        IReadOnlyDictionary<Guid, DiscountTargetSets> targets =
            await LoadTargetSetsAsync(connection, discountIds, customerId, cancellationToken);

        return rows
            .Select(row =>
            {
                DiscountTier[] rowTiers = [.. tiers[row.Id]];
                DiscountTargetSets set = targets[row.Id];
                HashSet<Guid> customerIds = [];
                if (set.HasCustomerRestrictions && set.CustomerMatched && customerId is Guid matched)
                {
                    customerIds.Add(matched);
                }

                return new DiscountCandidate(
                    Rehydrate(row, rowTiers),
                    set.ProductIds,
                    set.CategoryIds,
                    customerIds,
                    set.CustomerCategoryIds,
                    set.StoreCategoryIds,
                    set.VendorIds,
                    rowTiers,
                    set.ProductQuantities)
                {
                    AudienceEvaluated = true,
                    HasCustomerRestrictions = set.HasCustomerRestrictions,
                    CustomerMatched = set.CustomerMatched
                };
            })
            .ToArray();
    }

    internal static async Task<List<DiscountTierDataRow>> LoadTiersAsync(
        DbConnection connection,
        IReadOnlyList<Guid> discountIds,
        CancellationToken cancellationToken = default)
    {
        const string sql =
            """
            SELECT t.Id, t.DiscountId, t.ThresholdFrom, t.ThresholdTo, t.RewardKind, t.PercentValue, t.FixedAmount
            FROM [engagement].DiscountTiers AS t
            WHERE t.DiscountId IN @Ids
            ORDER BY t.ThresholdFrom, t.Id;
            """;

        return await QueryBatchesAsync<DiscountTierDataRow>(connection, sql, discountIds, cancellationToken);
    }

    internal static async Task<IReadOnlyDictionary<Guid, DiscountTargetSets>> LoadTargetSetsAsync(
        DbConnection connection,
        IReadOnlyList<Guid> discountIds,
        CancellationToken cancellationToken = default) =>
        await LoadTargetSetsAsync(connection, discountIds, customerId: null, cancellationToken);

    internal static async Task<IReadOnlyDictionary<Guid, DiscountTargetSets>> LoadTargetSetsAsync(
        DbConnection connection,
        IReadOnlyList<Guid> discountIds,
        Guid? customerId,
        CancellationToken cancellationToken = default)
    {
        var sets = discountIds.ToDictionary(
            id => id,
            _ => new DiscountTargetSets([], [], [], [], [], []));
        if (discountIds.Count == 0)
        {
            return sets;
        }

        const string productsSql =
            """
            SELECT t.DiscountId, t.ProductId, t.Quantity
            FROM [engagement].[DiscountProducts] AS t
            WHERE t.DiscountId IN @Ids
            """;
        foreach (DiscountProductTargetDataRow row in
            await QueryBatchesAsync<DiscountProductTargetDataRow>(
                connection, productsSql, discountIds, cancellationToken))
        {
            DiscountTargetSets target = sets[row.DiscountId];
            target.ProductIds.Add(row.ProductId);
            target.ProductQuantities[row.ProductId] = row.Quantity;
        }
        await FillAsync(
            connection,
            sets,
            discountIds,
            "DiscountCatalogCategories",
            "CategoryId",
            (set, id) => set.CategoryIds.Add(id),
            cancellationToken);
        IReadOnlyDictionary<Guid, bool> audience =
            await LoadCustomerAudienceAsync(connection, customerId, cancellationToken);
        foreach (Guid discountId in discountIds)
        {
            DiscountTargetSets set = sets[discountId];
            if (audience.TryGetValue(discountId, out bool matched))
            {
                set.HasCustomerRestrictions = true;
                set.CustomerMatched = matched;
            }
        }

        await FillAsync(
            connection,
            sets,
            discountIds,
            "DiscountCustomerCategories",
            "CustomerCategoryId",
            (set, id) => set.CustomerCategoryIds.Add(id),
            cancellationToken);
        await FillAsync(
            connection,
            sets,
            discountIds,
            "DiscountStoreCategories",
            "StoreCategoryId",
            (set, id) => set.StoreCategoryIds.Add(id),
            cancellationToken);
        await FillAsync(
            connection,
            sets,
            discountIds,
            "DiscountVendors",
            "VendorId",
            (set, id) => set.VendorIds.Add(id),
            cancellationToken);
        return sets;
    }

    private static async Task FillAsync(
        DbConnection connection,
        Dictionary<Guid, DiscountTargetSets> sets,
        IReadOnlyList<Guid> discountIds,
        string table,
        string column,
        Action<DiscountTargetSets, Guid> add,
        CancellationToken cancellationToken)
    {
        string sql =
            $"""
            SELECT t.Id, t.DiscountId, t.[{column}] AS TargetId
            FROM [engagement].[{table}] AS t
            WHERE t.DiscountId IN @Ids
            """;

        foreach (DiscountTargetDataRow row in await QueryBatchesAsync<DiscountTargetDataRow>(
            connection, sql, discountIds, cancellationToken))
        {
            add(sets[row.DiscountId], row.TargetId);
        }
    }

    private static async Task<List<T>> QueryBatchesAsync<T>(
        DbConnection connection,
        string sql,
        IReadOnlyList<Guid> discountIds,
        CancellationToken cancellationToken)
    {
        var rows = new List<T>();
        if (discountIds.Count == 0)
        {
            return rows;
        }

        for (int offset = 0; offset < discountIds.Count; offset += InClauseBatchSize)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Guid[] batch = [.. discountIds.Skip(offset).Take(InClauseBatchSize)];
            rows.AddRange((await connection.QueryAsync<T>(
                new CommandDefinition(sql, new { Ids = batch }, cancellationToken: cancellationToken))).AsList());
        }

        return rows;
    }

    private static Guid[] DistinctIds(IReadOnlyCollection<Guid>? ids) =>
        ids is null ? [] : [.. ids.Where(id => id != Guid.Empty).Distinct()];

    private static readonly DiscountSchemeScope EmptyScope = new([], [], null, [], [], [], false);

    private sealed record AudienceMatchRow(Guid DiscountId, bool Matched);

    private sealed record AudienceCacheEntry(
        long Version,
        DateTime ExpiresAtUtc,
        IReadOnlyDictionary<Guid, bool> MatchedByDiscount);
}
