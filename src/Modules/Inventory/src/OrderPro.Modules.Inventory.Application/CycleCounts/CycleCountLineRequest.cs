namespace OrderPro.Modules.Inventory.Application.CycleCounts;

public sealed record CycleCountLineRequest(
    Guid LotId,
    decimal CountedQuantity,
    string Reason);
