using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;
using System.Data.Common;
using Dapper;
using OrderPro.Modules.Engagement.Application.Abstractions.Targeting;

namespace OrderPro.Modules.Engagement.Application.Abstractions.Discounts;

internal static class DiscountSchemeLoader
{
    private const int InClauseBatchSize = 2000;

    internal const string DiscountColumns =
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
        d.CreatedAtUtc,
        d.RowVersion
        """;

    public static Discount Rehydrate(DiscountDataRow row, IReadOnlyList<DiscountTier> tiers) =>
        Discount.Rehydrate(
            row.Id, row.Name, row.Code, row.RequiresCode, row.Category, row.ReadValueKind(), row.Value,
            row.MinimumCartAmount, row.MaximumDiscountAmount, row.PaymentMethodId, row.ReadQuantityUnit(),
            row.MinimumQuantity, row.IsExclusive, row.IsActive, row.StartsAtUtc, row.EndsAtUtc,
            row.Priority, row.UsageLimit, row.UsageCount, row.ReservedUsageCount,
            row.MaximumDiscountedQuantity, row.DiscountedQuantity, row.ReservedDiscountedQuantity, tiers);

    public static DiscountTier RehydrateTier(DiscountTierDataRow row) =>
        DiscountTier.Rehydrate(
            row.Id,
            row.DiscountId,
            row.MinQuantity,
            row.MaxQuantity,
            row.MinAmount,
            row.MaxAmount,
            row.Value);

    public static async Task<IReadOnlyList<DiscountCandidate>> LoadRunningAsync(
        DbConnection connection,
        DateTime now,
        bool excludeRequiresCode,
        CancellationToken cancellationToken = default)
    {
        const string sql =
            """
            SELECT d.Id, d.Name, d.Code, d.RequiresCode, d.Category, d.ValueKind, d.Value,
                   d.MinimumCartAmount, d.MaximumDiscountAmount, d.PaymentMethodId, d.QuantityUnit,
                   d.MinimumQuantity, d.IsExclusive, d.IsActive, d.StartsAtUtc, d.EndsAtUtc, d.Priority,
                   d.UsageLimit, d.UsageCount, d.ReservedUsageCount, d.MaximumDiscountedQuantity,
                   d.DiscountedQuantity, d.ReservedDiscountedQuantity,
                   d.OutsourceId, d.OutsourceProductDiscountGroupId, d.CreatedAtUtc, d.RowVersion
            FROM [engagement].Discounts AS d
            WHERE d.IsActive = 1
              AND (@ExcludeRequiresCode = 0 OR d.RequiresCode = 0)
              AND (d.StartsAtUtc IS NULL OR d.StartsAtUtc <= @Now)
              AND (d.EndsAtUtc IS NULL OR d.EndsAtUtc >= @Now)
            ORDER BY d.Priority DESC, d.Id ASC;
            """;

        List<DiscountDataRow> rows = (await connection.QueryAsync<DiscountDataRow>(
            new CommandDefinition(
                sql,
                new { Now = now, ExcludeRequiresCode = excludeRequiresCode ? 1 : 0 },
                cancellationToken: cancellationToken))).AsList();
        return await AttachCandidatesAsync(connection, rows, cancellationToken);
    }

    public static async Task<IReadOnlyList<DiscountCandidate>> AttachCandidatesAsync(
        DbConnection connection,
        IReadOnlyList<DiscountDataRow> rows,
        CancellationToken cancellationToken = default)
    {
        if (rows.Count == 0)
        {
            return [];
        }

        Guid[] discountIds = [.. rows.Select(x => x.Id)];
        List<DiscountTierDataRow> tierRows = await LoadTiersAsync(connection, discountIds, cancellationToken);
        ILookup<Guid, DiscountTier> tiers = tierRows.ToLookup(x => x.DiscountId, RehydrateTier);
        IReadOnlyDictionary<Guid, DiscountTargetSets> targets =
            await LoadTargetSetsAsync(connection, discountIds, cancellationToken);

        return rows
            .Select(row =>
            {
                DiscountTier[] rowTiers = [.. tiers[row.Id]];
                DiscountTargetSets set = targets[row.Id];
                return new DiscountCandidate(
                    Rehydrate(row, rowTiers),
                    set.ProductIds,
                    set.CategoryIds,
                    set.CustomerIds,
                    set.CustomerCategoryIds,
                    set.StoreCategoryIds,
                    set.VendorIds,
                    rowTiers,
                    set.ProductQuantities);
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
            SELECT t.Id, t.DiscountId, t.MinQuantity, t.MaxQuantity, t.MinAmount, t.MaxAmount, t.Value
            FROM [engagement].DiscountTiers AS t
            WHERE t.DiscountId IN @Ids
            ORDER BY t.MinQuantity, t.MinAmount, t.Id;
            """;

        return await QueryBatchesAsync<DiscountTierDataRow>(connection, sql, discountIds, cancellationToken);
    }

    internal static async Task<IReadOnlyDictionary<Guid, DiscountTargetSets>> LoadTargetSetsAsync(
        DbConnection connection,
        IReadOnlyList<Guid> discountIds,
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
        await FillAsync(
            connection,
            sets,
            discountIds,
            "DiscountCustomers",
            "CustomerId",
            (set, id) => set.CustomerIds.Add(id),
            cancellationToken);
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
}
