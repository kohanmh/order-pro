namespace OrderPro.Modules.SalesAi.Application.Visits.Queries.ListVisits;

public sealed record ListedVisit(
    Guid Id,
    VisitNamedRef VisitorUser,
    VisitNamedRef? Customer,
    VisitNamedRef? Store,
    DateTime StartsAtUtc,
    DateTime EndsAtUtc,
    string Status,
    string DraftLinesJson,
    string OutreachJson);
