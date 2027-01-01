namespace OrderPro.Modules.MarketingIntel.Application.Scores.ReadModels;

public sealed record GetScoresRow(
    Guid Id,
    Guid UserId,
    Guid? CustomerId,
    string ScoreName,
    decimal Value,
    DateTime ComputedAtUtc);
