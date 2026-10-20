namespace OrderPro.Modules.MarketingIntel.Application.JourneyRuns.Queries.ListJourneyRuns;

public sealed record ListedJourneyRun(
    Guid Id,
    JourneyRunNamedRef User,
    JourneyRunNamedRef Journey,
    JourneyRunNamedRef? Customer,
    string Status,
    string Step,
    DateTime? WaitUntilUtc);
