using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Operational.Queries.ListContentDrafts;

public sealed record ListOperationalContentDraftsQuery : IQuery<IReadOnlyList<OperationalRecord>>;
