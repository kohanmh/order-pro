using System.Data.Common;
using Dapper;
using OrderPro.Modules.Engagement.Application.Abstractions.Targeting;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Application.Abstractions.Discounts;

internal sealed class DiscountDataRow
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Code { get; init; } = string.Empty;
    public bool RequiresCode { get; init; }
    public DiscountCategory Category { get; init; }
    public string ValueKind { get; init; } = string.Empty;
    public decimal Value { get; init; }
    public decimal MinimumCartAmount { get; init; }
    public decimal MaximumDiscountAmount { get; init; }
    public Guid? PaymentMethodId { get; init; }
    public string QuantityUnit { get; init; } = string.Empty;
    public int MinimumQuantity { get; init; }
    public bool IsExclusive { get; init; }
    public bool IsActive { get; init; }
    public DateTime? StartsAtUtc { get; init; }
    public DateTime? EndsAtUtc { get; init; }
    public int Priority { get; init; }
    public int UsageLimit { get; init; }
    public int UsageCount { get; init; }
    public int ReservedUsageCount { get; init; }
    public int MaximumDiscountedQuantity { get; init; }
    public int DiscountedQuantity { get; init; }
    public int ReservedDiscountedQuantity { get; init; }
    public decimal? OutsourceId { get; init; }
    public decimal? OutsourceProductDiscountGroupId { get; init; }
    public DateTime CreatedAtUtc { get; init; }
    public byte[] RowVersion { get; init; } = [];

    public PromotionValueKind ReadValueKind() =>
        Enum.TryParse((ValueKind ?? string.Empty).Trim(), true, out PromotionValueKind kind)
        && Enum.IsDefined(kind)
            ? kind
            : PromotionValueKind.Fixed;

    public DiscountQuantityUnit ReadQuantityUnit() => DiscountQuantityUnits.Parse(QuantityUnit);
}

internal sealed class DiscountTierDataRow
{
    public Guid Id { get; init; }
    public Guid DiscountId { get; init; }
    public int MinQuantity { get; init; }
    public int MaxQuantity { get; init; }
    public decimal MinAmount { get; init; }
    public decimal MaxAmount { get; init; }
    public decimal Value { get; init; }
}

internal sealed class DiscountTargetDataRow
{
    public Guid Id { get; init; }
    public Guid DiscountId { get; init; }
    public Guid TargetId { get; init; }
}

internal sealed class DiscountProductTargetDataRow
{
    public Guid DiscountId { get; init; }
    public Guid ProductId { get; init; }
    public int Quantity { get; init; }
}

internal static class DiscountSchemeLoader
{
    private const int InClauseBatchSize = 2000;

    internal const string DiscountColumns =
        """
        d.Id, d.Name, d.Code, d.RequiresCode, d.Category, d.ValueKind, d.Value,
        d.MinimumCartAmount, d.MaximumDiscountAmount, d.PaymentMethodId, d.QuantityUnit,
        d.MinimumQuantity, d.IsExclusive, d.IsActive, d.StartsAtUtc, d.EndsAtUtc, d.Priority,
        d.UsageLimit, d.UsageCount, d.ReservedUsageCount, d.MaximumDiscountedQuantity,
        d.DiscountedQuantity, d.ReservedDiscountedQuantity,
        d.OutsourceId, d.OutsourceProductDiscountGroupId, d.CreatedAtUtc, d.RowVersion
        """;

    public static Discount Rehydrate(DiscountDataRow row, IReadOnlyList<DiscountTier> tiers) =>
        Discount.Rehydrate(
            row.Id,
            row.Name,
            row.Code,
            row.RequiresCode,
            row.Category,
            row.ReadValueKind(),
            row.Value,
            row.MinimumCartAmount,
            row.MaximumDiscountAmount,
            row.PaymentMethodId,
            row.ReadQuantityUnit(),
            row.MinimumQuantity,
            row.IsExclusive,
            row.IsActive,
            row.StartsAtUtc,
            row.EndsAtUtc,
            row.Priority,
            row.UsageLimit,
            row.UsageCount,
            row.ReservedUsageCount,
            row.MaximumDiscountedQuantity,
            row.DiscountedQuantity,
            row.ReservedDiscountedQuantity,
            row.CreatedAtUtc,
            row.RowVersion ?? [],
            row.OutsourceId,
            row.OutsourceProductDiscountGroupId,
            null,
            tiers);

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
        bool excludeRequiresCode)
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
            sql,
            new { Now = now, ExcludeRequiresCode = excludeRequiresCode ? 1 : 0 })).AsList();
        return await AttachCandidatesAsync(connection, rows);
    }

    public static async Task<IReadOnlyList<DiscountCandidate>> AttachCandidatesAsync(
        DbConnection connection,
        IReadOnlyList<DiscountDataRow> rows)
    {
        if (rows.Count == 0)
        {
            return [];
        }

        Guid[] discountIds = [.. rows.Select(x => x.Id)];
        List<DiscountTierDataRow> tierRows = await LoadTiersAsync(connection, discountIds);
        ILookup<Guid, DiscountTier> tiers = tierRows.ToLookup(x => x.DiscountId, RehydrateTier);
        IReadOnlyDictionary<Guid, DiscountTargetSets> targets = await LoadTargetSetsAsync(connection, discountIds);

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
        IReadOnlyList<Guid> discountIds)
    {
        const string sql =
            """
            SELECT t.Id, t.DiscountId, t.MinQuantity, t.MaxQuantity, t.MinAmount, t.MaxAmount, t.Value
            FROM [engagement].DiscountTiers AS t
            WHERE t.DiscountId IN @Ids
            ORDER BY t.MinQuantity, t.MinAmount, t.Id;
            """;

        return await QueryBatchesAsync<DiscountTierDataRow>(connection, sql, discountIds);
    }

    internal static async Task<IReadOnlyDictionary<Guid, DiscountTargetSets>> LoadTargetSetsAsync(
        DbConnection connection,
        IReadOnlyList<Guid> discountIds)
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
            await QueryBatchesAsync<DiscountProductTargetDataRow>(connection, productsSql, discountIds))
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
            (set, id) => set.CategoryIds.Add(id));
        await FillAsync(connection, sets, discountIds, "DiscountCustomers", "CustomerId", (set, id) => set.CustomerIds.Add(id));
        await FillAsync(
            connection,
            sets,
            discountIds,
            "DiscountCustomerCategories",
            "CustomerCategoryId",
            (set, id) => set.CustomerCategoryIds.Add(id));
        await FillAsync(
            connection,
            sets,
            discountIds,
            "DiscountStoreCategories",
            "StoreCategoryId",
            (set, id) => set.StoreCategoryIds.Add(id));
        await FillAsync(connection, sets, discountIds, "DiscountVendors", "VendorId", (set, id) => set.VendorIds.Add(id));
        return sets;
    }

    private static async Task FillAsync(
        DbConnection connection,
        Dictionary<Guid, DiscountTargetSets> sets,
        IReadOnlyList<Guid> discountIds,
        string table,
        string column,
        Action<DiscountTargetSets, Guid> add)
    {
        string sql =
            $"""
            SELECT t.Id, t.DiscountId, t.[{column}] AS TargetId
            FROM [engagement].[{table}] AS t
            WHERE t.DiscountId IN @Ids
            """;

        foreach (DiscountTargetDataRow row in await QueryBatchesAsync<DiscountTargetDataRow>(connection, sql, discountIds))
        {
            add(sets[row.DiscountId], row.TargetId);
        }
    }

    private static async Task<List<T>> QueryBatchesAsync<T>(
        DbConnection connection,
        string sql,
        IReadOnlyList<Guid> discountIds)
    {
        var rows = new List<T>();
        if (discountIds.Count == 0)
        {
            return rows;
        }

        for (int offset = 0; offset < discountIds.Count; offset += InClauseBatchSize)
        {
            Guid[] batch = [.. discountIds.Skip(offset).Take(InClauseBatchSize)];
            rows.AddRange((await connection.QueryAsync<T>(sql, new { Ids = batch })).AsList());
        }

        return rows;
    }
}
