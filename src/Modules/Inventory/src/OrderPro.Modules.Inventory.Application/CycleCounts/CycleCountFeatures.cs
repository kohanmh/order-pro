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

public sealed record CycleCountLineResponse(
    Guid Id,
    Guid LotId,
    decimal CountedQuantity,
    decimal? SystemQuantity,
    decimal? VarianceQuantity,
    string Reason,
    string LotNumber = "",
    CycleCountNamedRef? Product = null);

public sealed record CycleCountDetailResponse(CycleCountResponse Header, IReadOnlyList<CycleCountLineResponse> Lines);

public sealed record CycleCountLineRequest(Guid LotId, decimal CountedQuantity, string Reason);
