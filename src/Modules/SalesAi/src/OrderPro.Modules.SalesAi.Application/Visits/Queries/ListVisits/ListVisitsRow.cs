namespace OrderPro.Modules.SalesAi.Application.Visits.Queries.ListVisits;

public sealed record ListVisitsRow(
        Guid Id,
        Guid VisitorUserId,
        Guid? CustomerId,
        Guid? StoreId,
        DateTime StartsAtUtc,
        DateTime EndsAtUtc,
        string Status,
        string DraftLinesJson,
        string OutreachJson);
