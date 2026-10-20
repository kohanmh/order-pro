using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Scores.Queries.GetScore;

public sealed record GetScoreQuery(Guid Id) : IQuery<ScoreResponse>;
