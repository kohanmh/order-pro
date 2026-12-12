namespace OrderPro.Modules.Inventory.Application.CycleCounts.Queries.GetCycleCount;

public sealed record CycleCountLineResponse(
    Guid Id,
    Guid LotId,
    decimal CountedQuantity,
    decimal? SystemQuantity,
    decimal? VarianceQuantity,
    string Reason,
    string LotNumber = "",
    CycleCountNamedRef? Product = null);

public sealed record CycleCountDetailResponse(
    CycleCountResponse Header,
    IReadOnlyList<CycleCountLineResponse> Lines);
