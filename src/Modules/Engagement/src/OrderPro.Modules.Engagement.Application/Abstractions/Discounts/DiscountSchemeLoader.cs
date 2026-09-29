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
    public PromotionValueKind ValueKind { get; init; }
    public decimal Value { get; init; }
    public decimal MinimumCartAmount { get; init; }
    public decimal MaximumDiscountAmount { get; init; }
    public Guid? PaymentMethodId { get; init; }
    public DiscountQuantityUnit QuantityUnit { get; init; }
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
    public string TargetingJson { get; init; } = "{}";
    public decimal? OutsourceId { get; init; }
    public decimal? OutsourceProductDiscountGroupId { get; init; }
    public DateTime CreatedAtUtc { get; init; }
    public byte[] RowVersion { get; init; } = [];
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

internal static class DiscountSchemeLoader
{
    private const int InClauseBatchSize = 2000;

    internal const string DiscountColumns =
        """
        d.Id, d.Name, d.Code, d.RequiresCode, d.Category, d.ValueKind, d.Value,
        d.MinimumCartAmount, d.MaximumDiscountAmount, d.PaymentMethodId, d.QuantityUnit,
        d.MinimumQuantity, d.IsExclusive, d.IsActive, d.StartsAtUtc, d.EndsAtUtc, d.Priority,
        d.UsageLimit, d.UsageCount, d.ReservedUsageCount, d.MaximumDiscountedQuantity,
        d.DiscountedQuantity, d.ReservedDiscountedQuantity, d.TargetingJson,
        d.OutsourceId, d.OutsourceProductDiscountGroupId, d.CreatedAtUtc, d.RowVersion
        """;

    public static Discount Rehydrate(DiscountDataRow row, IReadOnlyList<DiscountTier> tiers) =>
        Discount.Rehydrate(
            row.Id,
            row.Name,
            row.Code,
            row.RequiresCode,
            row.Category,
            row.ValueKind,
            row.Value,
            row.MinimumCartAmount,
            row.MaximumDiscountAmount,
            row.PaymentMethodId,
            row.QuantityUnit,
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
            row.TargetingJson,
            row.CreatedAtUtc,
            row.RowVersion ?? [],
            row.OutsourceId,
            row.OutsourceProductDiscountGroupId,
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
                   d.DiscountedQuantity, d.ReservedDiscountedQuantity, d.TargetingJson,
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

        List<DiscountTierDataRow> tierRows = await LoadTiersAsync(connection, rows.Select(x => x.Id).ToArray());
        ILookup<Guid, DiscountTier> tiers = tierRows
            .ToLookup(x => x.DiscountId, RehydrateTier);

        return rows
            .Select(row =>
            {
                DiscountTier[] rowTiers = tiers[row.Id].ToArray();
                Discount discount = Rehydrate(row, rowTiers);
                return CanonicalTargeting.ToCandidate(discount, rowTiers);
            })
            .ToArray();
    }

    internal static async Task<List<DiscountTierDataRow>> LoadTiersAsync(
        DbConnection connection,
        IReadOnlyList<Guid> discountIds)
    {
        if (discountIds.Count == 0)
        {
            return [];
        }

        const string tierSql =
            """
            SELECT t.Id, t.DiscountId, t.MinQuantity, t.MaxQuantity, t.MinAmount, t.MaxAmount, t.Value
            FROM [engagement].DiscountTiers AS t
            WHERE t.DiscountId IN @Ids
            ORDER BY t.MinQuantity, t.MinAmount, t.Id;
            """;

        var tierRows = new List<DiscountTierDataRow>();
        for (int offset = 0; offset < discountIds.Count; offset += InClauseBatchSize)
        {
            Guid[] batch = discountIds.Skip(offset).Take(InClauseBatchSize).ToArray();
            List<DiscountTierDataRow> page =
                (await connection.QueryAsync<DiscountTierDataRow>(tierSql, new { Ids = batch })).AsList();
            tierRows.AddRange(page);
        }

        return tierRows;
    }
}
