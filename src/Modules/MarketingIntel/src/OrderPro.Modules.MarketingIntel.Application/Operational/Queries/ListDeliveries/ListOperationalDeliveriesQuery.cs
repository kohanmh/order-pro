using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Operational.Queries.ListDeliveries;

public sealed record ListOperationalDeliveriesQuery : IQuery<IReadOnlyList<OperationalRecord>>;
