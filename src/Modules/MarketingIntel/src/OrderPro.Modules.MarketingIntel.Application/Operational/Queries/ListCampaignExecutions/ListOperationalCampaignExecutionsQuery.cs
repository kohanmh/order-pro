using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Operational.Queries.ListCampaignExecutions;

public sealed record ListOperationalCampaignExecutionsQuery(string SearchTerm = "") : IQuery<IReadOnlyList<OperationalRecord>>;
