namespace OrderPro.Modules.MarketingIntel.Application.JourneyRuns.ReadModels;

public sealed record GetJourneyRunRow(
    Guid Id,
    Guid JourneyId,
    string? JourneyName,
    Guid UserId,
    Guid? CustomerId,
    string Status,
    string Step,
    DateTime? WaitUntilUtc,
    string ContextJson,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);
