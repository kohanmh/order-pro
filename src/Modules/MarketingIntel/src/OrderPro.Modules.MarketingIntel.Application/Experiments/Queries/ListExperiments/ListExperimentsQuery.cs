using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Experiments.Queries.ListExperiments;

public sealed record ListExperimentsQuery(string SearchTerm = "") : IQuery<IReadOnlyList<ListedName>>;
