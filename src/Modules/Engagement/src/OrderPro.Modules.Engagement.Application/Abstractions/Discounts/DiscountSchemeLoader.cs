using System.Data;
using System.Data.Common;
using System.Diagnostics;
using System.Text.Json;
using Dapper;
using OrderPro.Modules.Engagement.Application.Abstractions.Targeting;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;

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
        DiscountSchemeLoadTelemetry.Begin();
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
        IReadOnlyList<DiscountCandidate> attached = await AttachCandidatesAsync(
            connection,
            scopedRows,
            effectiveScope.CustomerId,
            cancellationToken);
        if (DiscountSchemeLoadTelemetry.Current is { } loadedTelemetry)
        {
            loadedTelemetry.LoadedDiscountCount = attached.Count;
        }

        return attached;
    }

    public static async Task<IReadOnlyList<DiscountCandidate>> LoadByIdsAsync(
        DbConnection connection,
        IReadOnlyList<Guid> discountIds,
        Guid? customerId = null,
        CancellationToken cancellationToken = default)
    {
        Guid[] ids = [.. discountIds.Where(id => id != Guid.Empty).Distinct()];
        if (ids.Length == 0)
        {
            return [];
        }

        if (DiscountSchemeLoadTelemetry.Current is null)
        {
            DiscountSchemeLoadTelemetry.Begin();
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
            WHERE d.Id IN @Ids;
            """;

        List<DiscountDataRow> rows = [];
        for (int offset = 0; offset < ids.Length; offset += InClauseBatchSize)
        {
            Guid[] batch = [.. ids.Skip(offset).Take(InClauseBatchSize)];
            rows.AddRange((await connection.QueryAsync<DiscountDataRow>(
                new CommandDefinition(sql, new { Ids = batch }, cancellationToken: cancellationToken))).AsList());
        }

        return await AttachCandidatesAsync(connection, rows, customerId, cancellationToken);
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

    public static void InvalidateAudienceCache() => DiscountAudienceCache.Invalidate();

    /// <summary>
    /// Pre-filter on the small targeting tables with one JSON parse and one
    /// grouped match per active scope. Customer restrictions are evaluated only
    /// for the remaining candidate ids.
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
        if (DiscountSchemeLoadTelemetry.Current is { } telemetry)
        {
            telemetry.RequestedProductCount = scope.ProductIds?.Count ?? 0;
            telemetry.DistinctProductCount = productIds.Length;
        }

        string sql = DiscountCandidateSql.Build(
            productIds.Length > 0,
            categoryIds.Length > 0,
            scope.FilterAudienceCategories,
            vendorIds.Length > 0);

        var candidateWatch = Stopwatch.StartNew();
        Guid[] narrowed = (await connection.QueryAsync<Guid>(
            new CommandDefinition(
                sql,
                new
                {
                    Now = now,
                    ExcludeRequiresCode = excludeRequiresCode ? 1 : 0,
                    ProductIdsJson = JsonArray(productIds),
                    CategoryIdsJson = JsonArray(categoryIds),
                    CustomerCategoryIdsJson = JsonArray(customerCategoryIds),
                    StoreCategoryIdsJson = JsonArray(storeCategoryIds),
                    VendorIdsJson = JsonArray(vendorIds)
                },
                cancellationToken: cancellationToken))).ToArray();
        candidateWatch.Stop();
        if (DiscountSchemeLoadTelemetry.Current is { } candidateTelemetry)
        {
            candidateTelemetry.SqlCommandCount++;
            candidateTelemetry.CandidateQueryMs += candidateWatch.ElapsedMilliseconds;
            candidateTelemetry.CandidateDiscountCount = narrowed.Length;
        }

        if (narrowed.Length == 0)
        {
            return [];
        }

        IReadOnlyDictionary<Guid, bool> audience =
            await LoadCustomerAudienceAsync(connection, scope.CustomerId, narrowed, cancellationToken);
        Guid[] matched =
        [
            .. narrowed.Where(id =>
                !audience.TryGetValue(id, out bool customerMatched)
                || customerMatched)
        ];
        if (DiscountSchemeLoadTelemetry.Current is { } matchedTelemetry)
        {
            matchedTelemetry.AudienceMatchedCount = matched.Length;
        }

        return matched;
    }

    internal static async Task<IReadOnlyDictionary<Guid, bool>> LoadCustomerAudienceAsync(
        DbConnection connection,
        Guid? customerId,
        IReadOnlyCollection<Guid> candidateDiscountIds,
        CancellationToken cancellationToken)
    {
        Guid[] candidates = DistinctIds(candidateDiscountIds);
        if (candidates.Length == 0)
        {
            return new Dictionary<Guid, bool>();
        }

        HashSet<Guid> restricted = await LoadRestrictedDiscountIdsAsync(connection, cancellationToken);
        HashSet<Guid> matched = customerId is Guid id && id != Guid.Empty
            ? await LoadCustomerMatchedDiscountIdsAsync(connection, id, cancellationToken)
            : [];

        var result = new Dictionary<Guid, bool>();
        foreach (Guid discountId in candidates)
        {
            if (restricted.Contains(discountId))
            {
                result[discountId] = matched.Contains(discountId);
            }
        }

        return result;
    }

    private static async Task<HashSet<Guid>> LoadRestrictedDiscountIdsAsync(
        DbConnection connection,
        CancellationToken cancellationToken)
    {
        if (DiscountAudienceCache.TryReadRestricted(out HashSet<Guid> cached))
        {
            if (DiscountSchemeLoadTelemetry.Current is { } hitTelemetry)
            {
                hitTelemetry.AudienceCacheHit = true;
            }

            return cached;
        }

        SemaphoreSlim gate = DiscountAudienceCache.RestrictedGate;
        var wait = Stopwatch.StartNew();
        await gate.WaitAsync(cancellationToken);
        wait.Stop();
        if (DiscountSchemeLoadTelemetry.Current is { } waitTelemetry)
        {
            waitTelemetry.AudienceCacheWaitMs += wait.ElapsedMilliseconds;
        }

        try
        {
            if (DiscountAudienceCache.TryReadRestricted(out cached))
            {
                if (DiscountSchemeLoadTelemetry.Current is { } nestedHit)
                {
                    nestedHit.AudienceCacheHit = true;
                }

                return cached;
            }

            if (DiscountSchemeLoadTelemetry.Current is { } missTelemetry)
            {
                missTelemetry.AudienceCacheMiss = true;
            }

            long version = DiscountAudienceCache.Version;
            const string sql =
                """
                SELECT DISTINCT dc.DiscountId
                FROM [engagement].DiscountCustomers AS dc;
                """;
            var queryWatch = Stopwatch.StartNew();
            HashSet<Guid> loaded = [.. await connection.QueryAsync<Guid>(
                new CommandDefinition(sql, cancellationToken: cancellationToken))];
            queryWatch.Stop();
            DiscountAudienceCache.StoreRestricted(version, loaded);
            if (DiscountSchemeLoadTelemetry.Current is { } queryTelemetry)
            {
                queryTelemetry.SqlCommandCount++;
                queryTelemetry.AudienceQueryMs += queryWatch.ElapsedMilliseconds;
            }

            return loaded;
        }
        finally
        {
            gate.Release();
        }
    }

    private static async Task<HashSet<Guid>> LoadCustomerMatchedDiscountIdsAsync(
        DbConnection connection,
        Guid customerId,
        CancellationToken cancellationToken)
    {
        if (DiscountAudienceCache.TryReadCustomer(customerId, out HashSet<Guid> cached))
        {
            if (DiscountSchemeLoadTelemetry.Current is { } hitTelemetry)
            {
                hitTelemetry.AudienceCacheHit = true;
            }

            return cached;
        }

        SemaphoreSlim gate = DiscountAudienceCache.CustomerGate(customerId);
        var wait = Stopwatch.StartNew();
        await gate.WaitAsync(cancellationToken);
        wait.Stop();
        if (DiscountSchemeLoadTelemetry.Current is { } waitTelemetry)
        {
            waitTelemetry.AudienceCacheWaitMs += wait.ElapsedMilliseconds;
        }

        try
        {
            if (DiscountAudienceCache.TryReadCustomer(customerId, out cached))
            {
                if (DiscountSchemeLoadTelemetry.Current is { } nestedHit)
                {
                    nestedHit.AudienceCacheHit = true;
                }

                return cached;
            }

            if (DiscountSchemeLoadTelemetry.Current is { } missTelemetry)
            {
                missTelemetry.AudienceCacheMiss = true;
            }

            long version = DiscountAudienceCache.Version;
            const string sql =
                """
                SELECT DISTINCT dc.DiscountId
                FROM [engagement].DiscountCustomers AS dc
                WHERE dc.CustomerId = @CustomerId;
                """;
            var queryWatch = Stopwatch.StartNew();
            HashSet<Guid> loaded = [.. await connection.QueryAsync<Guid>(
                new CommandDefinition(
                    sql,
                    new { CustomerId = customerId },
                    cancellationToken: cancellationToken))];
            queryWatch.Stop();
            DiscountAudienceCache.StoreCustomer(customerId, version, loaded);
            if (DiscountSchemeLoadTelemetry.Current is { } queryTelemetry)
            {
                queryTelemetry.SqlCommandCount++;
                queryTelemetry.AudienceQueryMs += queryWatch.ElapsedMilliseconds;
            }

            return loaded;
        }
        finally
        {
            gate.Release();
        }
    }

    private static DbString JsonArray(Guid[] ids) =>
        new()
        {
            Value = JsonSerializer.Serialize(ids),
            IsAnsi = false,
            Length = -1
        };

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
        var tierWatch = Stopwatch.StartNew();
        List<DiscountTierDataRow> tierRows = await LoadTiersAsync(connection, discountIds, cancellationToken);
        tierWatch.Stop();
        if (DiscountSchemeLoadTelemetry.Current is { } tierTelemetry)
        {
            tierTelemetry.TierLoadMs += tierWatch.ElapsedMilliseconds;
            tierTelemetry.LoadedTierCount += tierRows.Count;
            tierTelemetry.SqlCommandCount++;
        }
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
        var targetWatch = Stopwatch.StartNew();
        IReadOnlyDictionary<Guid, DiscountTargetSets> targets =
            await LoadTargetSetsAsync(connection, discountIds, customerId, cancellationToken);
        targetWatch.Stop();
        if (DiscountSchemeLoadTelemetry.Current is { } targetTelemetry)
        {
            targetTelemetry.TargetLoadMs += targetWatch.ElapsedMilliseconds;
            targetTelemetry.LoadedTargetCount += targets.Values.Sum(set =>
                set.ProductIds.Count
                + set.CategoryIds.Count
                + set.CustomerCategoryIds.Count
                + set.StoreCategoryIds.Count
                + set.VendorIds.Count);
        }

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
            await LoadCustomerAudienceAsync(connection, customerId, discountIds, cancellationToken);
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
}
