namespace OrderPro.Modules.Inventory.Application.CycleCounts;

public sealed record CycleCountNamedRef(Guid Id, string Name);

public sealed record CycleCountResponse(
    Guid Id,
    string CountNumber,
    Guid WarehouseId,
    string Status,
    DateTime CountedAtUtc,
    DateTime? PostedAtUtc,
    int LineCount,
    string RowVersion,
    bool Replayed,
    CycleCountNamedRef? Warehouse = null);
