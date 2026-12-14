namespace OrderPro.Modules.Ordering.Application.Orders.Queries.GetVisitOrderSummaries;

public sealed record VisitOrderSummaryResponse(
    Guid Id,
    DateTime CreatedAtUtc,
    long TotalMinorUnits,
    string Currency);
