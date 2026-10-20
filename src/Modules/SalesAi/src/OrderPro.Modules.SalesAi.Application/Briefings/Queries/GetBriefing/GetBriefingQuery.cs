using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.SalesAi.Application.Briefings.Queries.GetBriefing;

public sealed record GetBriefingQuery(Guid Id) : IQuery<BriefingResponse>;
