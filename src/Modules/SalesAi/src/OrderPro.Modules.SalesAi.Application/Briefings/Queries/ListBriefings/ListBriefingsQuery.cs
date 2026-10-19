using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.SalesAi.Application.Briefings.Queries.ListBriefings;

public sealed record ListBriefingsQuery : IQuery<IReadOnlyList<ListedBriefing>>;
