using System.Text.Json;
using OrderPro.Modules.SalesAi.Application.Visits.Queries.ListVisits;

namespace OrderPro.Modules.SalesAi.Application.Visits.Queries.GetVisit;

public sealed record VisitResponse(
    Guid Id,
    VisitNamedRef VisitorUser,
    VisitNamedRef? Customer,
    VisitNamedRef? Store,
    VisitNamedRef? Briefing,
    VisitNamedRef? Opportunity,
    Guid? JourneyRunId,
    DateTime StartsAtUtc,
    DateTime EndsAtUtc,
    string Status,
    string Channel,
    JsonElement DraftLinesJson,
    DateTime? DraftPreparedAtUtc,
    DateTime? NotifiedAtUtc,
    DateTime? OpenedAtUtc,
    DateTime? CompletedAtUtc,
    string Outcome,
    JsonElement OutreachJson,
    JsonElement FollowupJson,
    JsonElement MetadataJson,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);
