namespace OrderPro.Modules.MarketingIntel.Application.Scores.ReadModels;

public sealed record GetScoreRow(
    Guid Id,
    Guid UserId,
    Guid? CustomerId,
    string ScoreName,
    decimal Value,
    string Label,
    DateTime ComputedAtUtc);
