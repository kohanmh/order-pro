using OrderPro.Modules.MarketingIntel.Application.Scores.Queries.GetScores;

namespace OrderPro.Modules.MarketingIntel.Application.Scores.Queries.GetScore;

public sealed record ScoreResponse(
    Guid Id,
    ScoreNamedRef User,
    ScoreNamedRef? Customer,
    string ScoreName,
    decimal Value,
    string Label,
    DateTime ComputedAtUtc);
