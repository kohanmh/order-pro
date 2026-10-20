namespace OrderPro.Modules.MarketingIntel.Application.Scores.Queries.GetScores;

public sealed record ListedScoreRow(
    Guid Id,
    Guid UserId,
    ScoreNamedRef? Customer,
    string ScoreName,
    decimal Value,
    DateTime ComputedAtUtc);
