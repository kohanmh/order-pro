using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Inventory.Application.CycleCounts;

public sealed record GetCycleCountQuery(Guid CycleCountId) : IQuery<CycleCountDetailResponse>;
