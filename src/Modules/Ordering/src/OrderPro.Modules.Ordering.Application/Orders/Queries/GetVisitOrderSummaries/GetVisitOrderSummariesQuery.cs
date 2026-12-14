namespace OrderPro.Modules.Ordering.Application.Orders.Queries.GetVisitOrderSummaries;

public sealed record GetVisitOrderSummariesQuery(
    Guid VisitId,
    Guid? CreatedByUserId = null) : IQuery<IReadOnlyList<VisitOrderSummaryResponse>>;
