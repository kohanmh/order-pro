using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Scores.Queries.ListScores;

public sealed record ListAllScoresQuery : IQuery<IReadOnlyList<ListedScoreRow>>;
