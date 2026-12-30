using System.Data;
using System.Data.Common;
using System.Diagnostics;
using System.Text.Json;
using System.Threading;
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
    bool FilterAudienceCategories = false,
    bool FilterVendors = false,
    Guid? StoreId = null,
    IReadOnlyCollection<Guid>? VendorBranchIds = null,
    DiscountScopeState State = DiscountScopeState.Unrestricted,
    bool PublicAudienceOnly = false);

internal static class DiscountSchemeLoader
{
    internal const int SqlServerMaxParameters = 2100;
    internal const int InClauseReservedParameters = 16;
    internal const int InClauseBatchSize = 2000;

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
            row.MinimumCartAmount, row.MaximumDiscountAmount, row.PaymentMethodId,
            row.MinimumQuantity, row.IsExclusive, row.IsActive, row.StartsAtUtc, row.EndsAtUtc,
            row.Priority, row.UsageLimit, row.UsageCount, row.ReservedUsageCount,
            row.MaximumDiscountedQuantity, row.DiscountedQuantity, row.ReservedDiscountedQuantity, tiers,
            row.ComboRulesJson is { } json ? JsonSerializer.Deserialize<ComboDiscountRules>(json) : null,
            row.ImagePath);

    public static DiscountTier RehydrateTier(DiscountTierDataRow row) =>
        TryRehydrateTier(row, [], [], [])
        ?? throw new InvalidOperationException($"Discount tier {row.Id} has an invalid calculation basis or reward kind.");

    private static DiscountTier? TryRehydrateTier(
        DiscountTierDataRow row,
        IReadOnlyList<DiscountTierGiftOptionDataRow> options,
        IReadOnlyList<DiscountTierGiftItemDataRow> items,
        IReadOnlyList<DiscountTierProductDataRow> products)
    {
        if (!VolumeTierRewardKinds.TryParse(row.RewardKind, out VolumeTierRewardKind kind)
            || row.RewardScope is not (0 or 1))
        {
            return null;
        }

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
                        .ToArray(),
                    option.Title))
        ];
        DiscountTierProduct[] tierProducts =
        [
            .. products.Where(product => product.DiscountTierId == row.Id)
                .Select(product => DiscountTierProduct.Rehydrate(
                    product.Id,
                    product.DiscountTierId,
                    product.ProductId,
                    product.MinQuantity,
                    product.MaxQuantity,
                    product.IsRequired))
        ];
        var tier = DiscountTier.Rehydrate(
            row.Id,
            row.DiscountId,
            row.TierOrder,
            kind,
            row.PercentValue,
            row.FixedAmount,
            gifts,
            tierProducts,
            row.MinQuantity,
            row.MaxQuantity,
            row.MinCartons,
            row.MaxCartons,
            row.MinAmount,
            row.MaxAmount,
            row.MinDistinctProducts,
            row.MaxDistinctProducts,
            (VolumeRewardScope)row.RewardScope);
        return HasEffectiveCondition(tier) ? tier : null;
    }

    private static bool HasEffectiveCondition(DiscountTier tier) =>
        tier.HasTierLevelCondition
        || tier.Products.Any(product =>
            product.IsRequired || product.MinQuantity is not null || product.MaxQuantity is not null);

    public static async Task<IReadOnlyList<DiscountCandidate>> LoadRunningAsync(
        DbConnection connection,
        DateTime now,
        bool excludeRequiresCode,
        DiscountSchemeScope? scope = null,
        CancellationToken cancellationToken = default)
    {
        DiscountSchemeScope effectiveScope = scope ?? EmptyScope;
        DiscountSchemeLoadTelemetry.Begin();
        if (effectiveScope.State is DiscountScopeState.Empty
            or DiscountScopeState.Invalid
            or DiscountScopeState.Failed)
        {
            return [];
        }

        Guid[] candidateIds = await LoadScopedCandidateIdsAsync(
            connection, now, excludeRequiresCode, effectiveScope, cancellationToken);
        if (candidateIds.Length == 0)
        {
            return [];
        }

        const string scopedSql =
            """
            SELECT d.Id, d.Name, d.Code, d.RequiresCode, d.Category, d.ValueKind, d.Value,
                   d.MinimumCartAmount, d.MaximumDiscountAmount, d.PaymentMethodId,
                   d.MinimumQuantity, d.IsExclusive, d.IsActive, d.StartsAtUtc, d.EndsAtUtc, d.Priority,
                   d.UsageLimit, d.UsageCount, d.ReservedUsageCount, d.MaximumDiscountedQuantity,
                   d.DiscountedQuantity, d.ReservedDiscountedQuantity,
                   d.OutsourceId, d.OutsourceProductDiscountGroupId, d.CreatedAtUtc, d.RowVersion, d.ComboRulesJson, d.ImagePath
            FROM [engagement].Discounts AS d
            WHERE d.Id IN @Ids
            ORDER BY d.Priority DESC, d.Id ASC;
            """;

        List<DiscountDataRow> scopedRows = [];
        for (int offset = 0; offset < candidateIds.Length; offset += InClauseBatchSize)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Guid[] batch = [.. candidateIds.Skip(offset).Take(InClauseBatchSize)];
            scopedRows.AddRange((await connection.QueryAsync<DiscountDataRow>(
                new CommandDefinition(
                    scopedSql,
                    new { Ids = batch },
                    cancellationToken: cancellationToken))).AsList());
            DiscountSchemeLoadTelemetry.Current?.AddSqlCommands();
            DiscountSchemeLoadTelemetry.Current?.ObserveSqlParameters(batch.Length);
        }

        scopedRows =
        [
            .. scopedRows
                .OrderByDescending(row => row.Priority)
                .ThenBy(row => row.Id)
        ];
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
                   d.MinimumCartAmount, d.MaximumDiscountAmount, d.PaymentMethodId,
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
            DiscountSchemeLoadTelemetry.Current?.AddSqlCommands();
            DiscountSchemeLoadTelemetry.Current?.ObserveSqlParameters(batch.Length);
        }

        rows =
        [
            .. rows
                .OrderByDescending(row => row.Priority)
                .ThenBy(row => row.Id)
        ];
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
                   d.MinimumCartAmount, d.MaximumDiscountAmount, d.PaymentMethodId,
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
    /// Pre-filter on the targeting tables with one JSON parse and one grouped
    /// match per active scope. Direct customer membership is decided in the
    /// same SQL, and the restriction flag is kept for later classification.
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
        Guid customerId = scope.CustomerId is Guid scopedCustomer && scopedCustomer != Guid.Empty
            ? scopedCustomer
            : Guid.Empty;
        if (DiscountSchemeLoadTelemetry.Current is { } telemetry)
        {
            telemetry.RequestedProductCount = scope.ProductIds?.Count ?? 0;
            telemetry.DistinctProductCount = productIds.Length;
        }

        bool hasCustomer = customerId != Guid.Empty && !scope.PublicAudienceOnly;
        string sql = DiscountCandidateSql.Build(
            productIds.Length > 0,
            categoryIds.Length > 0,
            scope.FilterAudienceCategories,
            scope.FilterVendors || vendorIds.Length > 0,
            scope.PublicAudienceOnly,
            hasCustomer);

        var candidateWatch = Stopwatch.StartNew();
        DiscountCandidateSelectionRow[] selected = (await connection.QueryAsync<DiscountCandidateSelectionRow>(
            new CommandDefinition(
                sql,
                new
                {
                    Now = now,
                    ExcludeRequiresCode = excludeRequiresCode ? 1 : 0,
                    CustomerId = customerId,
                    HasCustomer = hasCustomer ? 1 : 0,
                    ProductIdsJson = JsonArray(productIds),
                    CategoryIdsJson = JsonArray(categoryIds),
                    CustomerCategoryIdsJson = JsonArray(customerCategoryIds),
                    StoreCategoryIdsJson = JsonArray(storeCategoryIds),
                    VendorIdsJson = JsonArray(vendorIds)
                },
                cancellationToken: cancellationToken))).ToArray();
        candidateWatch.Stop();
        Guid[] matched = [.. selected.Select(row => row.DiscountId)];
        if (DiscountSchemeLoadTelemetry.Current is { } candidateTelemetry)
        {
            candidateTelemetry.AddSqlCommands();
            candidateTelemetry.AddCandidateQueryMs(candidateWatch.ElapsedMilliseconds);
            candidateTelemetry.CandidateDiscountCount = matched.Length;
            candidateTelemetry.AudienceMatchedCount = matched.Length;
        }

        if (matched.Length == 0)
        {
            return [];
        }

        var audience = new Dictionary<Guid, bool>();
        foreach (DiscountCandidateSelectionRow row in selected)
        {
            if (row.HasCustomerRestrictions)
            {
                audience[row.DiscountId] = hasCustomer;
            }
        }

        RememberRequestAudience(scope.CustomerId, matched, audience);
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

        if (TryReadRequestAudience(customerId, candidates, out Dictionary<Guid, bool> memoized))
        {
            DiscountSchemeLoadTelemetry.Current?.AddCacheHit();
            return memoized;
        }

        var restrictedMatched = new Dictionary<Guid, bool>();
        var unknown = new List<Guid>(candidates.Length);
        foreach (Guid discountId in candidates)
        {
            if (DiscountAudienceCache.TryGetKnownRestriction(discountId, out bool restricted))
            {
                if (!restricted)
                {
                    continue;
                }

                if (customerId is Guid knownCustomer
                    && knownCustomer != Guid.Empty
                    && DiscountAudienceCache.TryGetCustomerMatch(knownCustomer, discountId, out bool cachedMatch))
                {
                    restrictedMatched[discountId] = cachedMatch;
                    DiscountSchemeLoadTelemetry.Current?.AddCacheHit();
                    if (DiscountSchemeLoadTelemetry.Current is { } hitTelemetry)
                    {
                        hitTelemetry.AudienceCacheHit = true;
                    }

                    continue;
                }

                if (customerId is not Guid || customerId == Guid.Empty)
                {
                    restrictedMatched[discountId] = false;
                    DiscountSchemeLoadTelemetry.Current?.AddCacheHit();
                    continue;
                }
            }

            unknown.Add(discountId);
        }

        if (unknown.Count > 0)
        {
            SemaphoreSlim gate = customerId is Guid gateCustomer && gateCustomer != Guid.Empty
                ? DiscountAudienceCache.CustomerGate(gateCustomer)
                : DiscountAudienceCache.RestrictedGate;
            var waitWatch = Stopwatch.StartNew();
            await gate.WaitAsync(cancellationToken);
            waitWatch.Stop();
            DiscountSchemeLoadTelemetry.Current?.AddAudienceCacheWaitMs(waitWatch.ElapsedMilliseconds);
            try
            {
                unknown.Clear();
                foreach (Guid discountId in candidates)
                {
                    if (restrictedMatched.ContainsKey(discountId))
                    {
                        continue;
                    }

                    if (DiscountAudienceCache.TryGetKnownRestriction(discountId, out bool restricted)
                        && (!restricted
                            || customerId is not Guid || customerId == Guid.Empty
                            || DiscountAudienceCache.TryGetCustomerMatch(customerId.Value, discountId, out _)))
                    {
                        if (!restricted)
                        {
                            continue;
                        }

                        if (customerId is Guid knownCustomer
                            && knownCustomer != Guid.Empty
                            && DiscountAudienceCache.TryGetCustomerMatch(knownCustomer, discountId, out bool cachedMatch))
                        {
                            restrictedMatched[discountId] = cachedMatch;
                            continue;
                        }

                        if (customerId is not Guid || customerId == Guid.Empty)
                        {
                            restrictedMatched[discountId] = false;
                            continue;
                        }
                    }

                    unknown.Add(discountId);
                }

                if (unknown.Count == 0)
                {
                    DiscountSchemeLoadTelemetry.Current?.AddCacheHit();
                }
                else
                {
                    DiscountSchemeLoadTelemetry.Current?.AddCacheMiss();
                    if (DiscountSchemeLoadTelemetry.Current is { } missTelemetry)
                    {
                        missTelemetry.AudienceCacheMiss = true;
                    }

                    IReadOnlyDictionary<Guid, bool> loaded = await QueryCombinedAudienceAsync(
                        connection,
                        customerId,
                        unknown,
                        cancellationToken);
                    foreach (Guid discountId in unknown)
                    {
                        bool restricted = loaded.TryGetValue(discountId, out bool matched);
                        DiscountAudienceCache.RememberRestriction(discountId, restricted);
                        if (restricted)
                        {
                            restrictedMatched[discountId] = matched;
                            if (customerId is Guid cacheCustomer && cacheCustomer != Guid.Empty)
                            {
                                DiscountAudienceCache.RememberCustomerMatch(cacheCustomer, discountId, matched);
                            }
                        }
                    }
                }
            }
            finally
            {
                gate.Release();
            }
        }

        IReadOnlyDictionary<Guid, bool> result =
            DiscountAudienceClassification.FromRestrictedRows(
                candidates,
                restrictedMatched.Select(pair =>
                    new DiscountAudienceClassification.AudienceRow(pair.Key, pair.Value)));
        RememberRequestAudience(customerId, candidates, result);
        return result;
    }

    private static bool TryReadRequestAudience(
        Guid? customerId,
        IReadOnlyList<Guid> candidates,
        out Dictionary<Guid, bool> audience)
    {
        audience = [];
        if (DiscountSchemeLoadTelemetry.Current is not { } telemetry
            || telemetry.AudienceMemoCustomerId != customerId)
        {
            return false;
        }

        foreach (Guid discountId in candidates)
        {
            if (!telemetry.AudienceMemoSeen.Contains(discountId))
            {
                return false;
            }

            if (telemetry.AudienceMemo.TryGetValue(discountId, out bool matched))
            {
                audience[discountId] = matched;
            }
        }

        return true;
    }

    private static void RememberRequestAudience(
        Guid? customerId,
        IReadOnlyList<Guid> candidates,
        IReadOnlyDictionary<Guid, bool> audience)
    {
        if (DiscountSchemeLoadTelemetry.Current is not { } telemetry)
        {
            return;
        }

        if (telemetry.AudienceMemoCustomerId != customerId)
        {
            telemetry.AudienceMemo.Clear();
            telemetry.AudienceMemoSeen.Clear();
            telemetry.AudienceMemoCustomerId = customerId;
        }

        foreach (Guid discountId in candidates)
        {
            telemetry.AudienceMemoSeen.Add(discountId);
            if (audience.TryGetValue(discountId, out bool matched))
            {
                telemetry.AudienceMemo[discountId] = matched;
            }
            else
            {
                telemetry.AudienceMemo.Remove(discountId);
            }
        }
    }

    private static async Task<IReadOnlyDictionary<Guid, bool>> QueryCombinedAudienceAsync(
        DbConnection connection,
        Guid? customerId,
        IReadOnlyList<Guid> candidateDiscountIds,
        CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT dc.DiscountId,
                   MAX(CASE WHEN @HasCustomer = 1 AND dc.CustomerId = @CustomerId THEN 1 ELSE 0 END) AS Matched
            FROM [engagement].DiscountCustomers AS dc
            WHERE dc.DiscountId IN @Ids
            GROUP BY dc.DiscountId;
            """;

        var rows = new List<DiscountAudienceClassification.AudienceRow>();
        Guid[] ids = [.. candidateDiscountIds];
        var queryWatch = Stopwatch.StartNew();
        Guid customer = customerId is Guid id && id != Guid.Empty ? id : Guid.Empty;
        int hasCustomer = customer == Guid.Empty ? 0 : 1;
        for (int offset = 0; offset < ids.Length; offset += InClauseBatchSize)
        {
            Guid[] batch = [.. ids.Skip(offset).Take(InClauseBatchSize)];
            IEnumerable<AudienceQueryRow> batchRows = await connection.QueryAsync<AudienceQueryRow>(
                new CommandDefinition(
                    sql,
                    new { CustomerId = customer, HasCustomer = hasCustomer, Ids = batch },
                    cancellationToken: cancellationToken));
            foreach (AudienceQueryRow row in batchRows)
            {
                rows.Add(new DiscountAudienceClassification.AudienceRow(row.DiscountId, row.Matched == 1));
            }

            DiscountSchemeLoadTelemetry.Current?.AddSqlCommands();
            DiscountSchemeLoadTelemetry.Current?.ObserveSqlParameters(batch.Length + 2);
        }

        queryWatch.Stop();
        DiscountSchemeLoadTelemetry.Current?.AddAudienceQueryMs(queryWatch.ElapsedMilliseconds);
        return DiscountAudienceClassification.FromRestrictedRows(candidateDiscountIds, rows);
    }

    private sealed record AudienceQueryRow(Guid DiscountId, int Matched);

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
            tierTelemetry.AddTierLoadMs(tierWatch.ElapsedMilliseconds);
            tierTelemetry.LoadedTierCount += tierRows.Count;
        }
        List<DiscountTierProductDataRow> tierProductRows = await QueryBatchesAsync<DiscountTierProductDataRow>(
            connection,
            """
            SELECT p.Id, p.DiscountTierId, p.ProductId, p.MinQuantity, p.MaxQuantity, p.IsRequired
            FROM [engagement].DiscountTierProducts AS p
            INNER JOIN [engagement].DiscountTiers AS t ON t.Id = p.DiscountTierId
            WHERE t.DiscountId IN @Ids
            ORDER BY p.DiscountTierId, p.ProductId
            """,
            discountIds,
            cancellationToken);
        List<DiscountTierGiftOptionDataRow> optionRows = await QueryBatchesAsync<DiscountTierGiftOptionDataRow>(
            connection,
            """
            SELECT o.Id, o.TierId, o.SortOrder, o.Title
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
        HashSet<Guid> invalidVolumeDiscountIds = [];
        var mappedTiers = new List<(Guid DiscountId, DiscountTier Tier)>(tierRows.Count);
        foreach (DiscountTierDataRow row in tierRows)
        {
            DiscountTier? tier = TryRehydrateTier(row, optionRows, itemRows, tierProductRows);
            if (tier is null)
            {
                invalidVolumeDiscountIds.Add(row.DiscountId);
                continue;
            }

            mappedTiers.Add((row.DiscountId, tier));
        }

        ILookup<Guid, DiscountTier> tiers = mappedTiers
            .ToLookup(item => item.DiscountId, item => item.Tier);
        var targetWatch = Stopwatch.StartNew();
        IReadOnlyDictionary<Guid, DiscountTargetSets> targets =
            await LoadTargetSetsAsync(connection, discountIds, customerId, cancellationToken);
        targetWatch.Stop();
        if (DiscountSchemeLoadTelemetry.Current is { } targetTelemetry)
        {
            targetTelemetry.AddTargetLoadMs(targetWatch.ElapsedMilliseconds);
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
                DiscountTier[] rowTiers = [.. tiers[row.Id].OrderBy(tier => tier.TierOrder).ThenBy(tier => tier.Id)];
                DiscountTargetSets set = targets[row.Id];
                HashSet<Guid> customerIds = [];
                if (set.HasCustomerRestrictions && set.CustomerMatched && customerId is Guid matched)
                {
                    customerIds.Add(matched);
                }

                bool volume = row.Category == DiscountCategory.Volume;
                if (volume && (rowTiers.Length == 0 || invalidVolumeDiscountIds.Contains(row.Id)))
                {
                    if (DiscountSchemeLoadTelemetry.Current is { } skipTelemetry)
                    {
                        skipTelemetry.SkippedInvalidVolumeSchemeIds.Add(row.Id);
                        skipTelemetry.SkippedInvalidVolumeSchemeCount =
                            skipTelemetry.SkippedInvalidVolumeSchemeIds.Count;
                    }

                    return null;
                }

                HashSet<Guid> productIds = volume
                    ? [.. rowTiers.SelectMany(tier => tier.ProductIds)]
                    : set.ProductIds;
                return new DiscountCandidate(
                    Rehydrate(row, rowTiers),
                    productIds,
                    set.CategoryIds,
                    customerIds,
                    set.CustomerCategoryIds,
                    set.StoreCategoryIds,
                    set.VendorIds,
                    rowTiers,
                    volume ? productIds.ToDictionary(id => id, _ => 0) : set.ProductQuantities)
                {
                    AudienceEvaluated = true,
                    HasCustomerRestrictions = set.HasCustomerRestrictions,
                    CustomerMatched = set.CustomerMatched
                };
            })
            .OfType<DiscountCandidate>()
            .ToArray();
    }

    internal static async Task<List<DiscountTierDataRow>> LoadTiersAsync(
        DbConnection connection,
        IReadOnlyList<Guid> discountIds,
        CancellationToken cancellationToken = default)
    {
        const string sql =
            """
            SELECT t.Id, t.DiscountId, t.MinQuantity, t.MaxQuantity, t.MinCartons, t.MaxCartons,
                   t.MinAmount, t.MaxAmount, t.RewardKind, t.PercentValue, t.FixedAmount,
                   t.TierOrder, t.RewardScope, t.MinDistinctProducts, t.MaxDistinctProducts
            FROM [engagement].DiscountTiers AS t
            WHERE t.DiscountId IN @Ids
            ORDER BY t.TierOrder, t.Id;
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
        IReadOnlyDictionary<Guid, bool> audience;
        if (TryReadRequestAudience(customerId, discountIds, out Dictionary<Guid, bool> memoized))
        {
            audience = memoized;
            DiscountSchemeLoadTelemetry.Current?.AddCacheHit();
        }
        else
        {
            audience = await LoadCustomerAudienceAsync(connection, customerId, discountIds, cancellationToken);
        }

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

        Guid[] distinctIds = [.. discountIds.Where(id => id != Guid.Empty).Distinct()];
        for (int offset = 0; offset < distinctIds.Length; offset += InClauseBatchSize)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Guid[] batch = [.. distinctIds.Skip(offset).Take(InClauseBatchSize)];
            rows.AddRange((await connection.QueryAsync<T>(
                new CommandDefinition(sql, new { Ids = batch }, cancellationToken: cancellationToken))).AsList());
            DiscountSchemeLoadTelemetry.Current?.AddSqlCommands();
            DiscountSchemeLoadTelemetry.Current?.ObserveSqlParameters(batch.Length);
        }

        return rows;
    }

    private static Guid[] DistinctIds(IReadOnlyCollection<Guid>? ids) =>
        ids is null ? [] : [.. ids.Where(id => id != Guid.Empty).Distinct()];

    private static readonly DiscountSchemeScope EmptyScope = new([], [], null, [], [], [], false);
}
