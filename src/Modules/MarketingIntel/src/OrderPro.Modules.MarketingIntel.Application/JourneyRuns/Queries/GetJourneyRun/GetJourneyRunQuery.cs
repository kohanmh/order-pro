using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.JourneyRuns.Queries.GetJourneyRun;

public sealed record GetJourneyRunQuery(Guid Id) : IQuery<JourneyRunResponse>;
