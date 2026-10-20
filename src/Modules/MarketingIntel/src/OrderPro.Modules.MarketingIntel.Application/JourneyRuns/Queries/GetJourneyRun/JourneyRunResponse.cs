using OrderPro.Modules.MarketingIntel.Application.JourneyRuns.Queries.ListJourneyRuns;

namespace OrderPro.Modules.MarketingIntel.Application.JourneyRuns.Queries.GetJourneyRun;

public sealed record JourneyRunResponse(
    Guid Id,
    JourneyRunNamedRef User,
    JourneyRunNamedRef Journey,
    JourneyRunNamedRef? Customer,
    string Status,
    string Step,
    DateTime? WaitUntilUtc,
    string ContextJson,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);
