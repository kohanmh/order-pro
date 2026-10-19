namespace OrderPro.Modules.SalesAi.Application.Visits.Queries.ListVisits;

public sealed record ListedVisit(
    Guid Id,
    Guid VisitorUserId,
    Guid? CustomerId,
    DateTime StartsAtUtc,
    DateTime EndsAtUtc,
    string Status,
    string DraftLinesJson,
    string OutreachJson);
