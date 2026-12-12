using OrderPro.Modules.Inventory.Domain.Documents;

namespace OrderPro.Modules.Inventory.Application.CycleCounts;

internal static class CycleCountMapping
{
    internal static CycleCountResponse Map(CountRow row, bool replayed = false) =>
        new(
            row.Id,
            row.CountNumber,
            row.WarehouseId,
            row.Status,
            row.CountedAtUtc,
            row.PostedAtUtc,
            row.LineCount,
            Convert.ToBase64String(row.RowVersion),
            replayed,
            new CycleCountNamedRef(row.WarehouseId, row.WarehouseName ?? string.Empty));

    internal static CycleCountResponse Map(CycleCount count, int lineCount, bool replayed) =>
        new(
            count.Id,
            count.CountNumber,
            count.WarehouseId,
            count.Status.ToString(),
            count.CountedAtUtc,
            count.PostedAtUtc,
            lineCount,
            Convert.ToBase64String(count.RowVersion ?? []),
            replayed);

    internal sealed record CountRow(
        Guid Id,
        string CountNumber,
        Guid WarehouseId,
        string Status,
        DateTime CountedAtUtc,
        DateTime? PostedAtUtc,
        int LineCount,
        byte[] RowVersion,
        string? WarehouseName = null);
}
