using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Operational.Queries.ListWebhooks;

public sealed record ListOperationalWebhooksQuery : IQuery<IReadOnlyList<OperationalRecord>>;
