namespace OrderPro.Modules.MarketingIntel.Application.JourneyRuns.ReadModels;

public sealed record ListJourneyRunsRow(
    Guid Id,
    Guid JourneyId,
    string? JourneyName,
    Guid UserId,
    Guid? CustomerId,
    string Status,
    string Step,
    DateTime? WaitUntilUtc);
