using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.SalesAi.Application.Decisions.Queries.ListDecisions;

public sealed record ListDecisionsQuery : IQuery<IReadOnlyList<ListedDecision>>;
