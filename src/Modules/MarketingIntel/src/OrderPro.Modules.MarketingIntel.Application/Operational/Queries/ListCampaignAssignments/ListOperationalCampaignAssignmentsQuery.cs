using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Operational.Queries.ListCampaignAssignments;

public sealed record ListOperationalCampaignAssignmentsQuery(string SearchTerm = "") : IQuery<IReadOnlyList<OperationalRecord>>;
