namespace OrderPro.Modules.Inventory.Application.CycleCounts.Queries.GetCycleCount;

public sealed record GetCycleCountQuery(Guid CycleCountId) : IQuery<CycleCountDetailResponse>;
