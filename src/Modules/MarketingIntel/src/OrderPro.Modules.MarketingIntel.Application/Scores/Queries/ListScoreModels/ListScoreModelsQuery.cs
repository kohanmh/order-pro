using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Scores.Queries.ListScoreModels;

public sealed record ListScoreModelsQuery : IQuery<IReadOnlyList<string>>;
