namespace OrderPro.Modules.FieldSales.Application.Visits.Queries.GetVisitActivities;

public sealed record VisitActivityResponse(
    Guid Id,
    string Action,
    DateTime OccurredAtUtc,
    string? MetadataJson);

