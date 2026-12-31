using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.PublicApi;

public interface IOrderingVisitOrdersApi
{
    /// <summary>
    /// In-process batch of order summaries for a FieldSales visit.
    /// Ownership stays in Ordering; callers must not query [ordering] tables.
    /// </summary>
    Task<IReadOnlyList<OrderingVisitOrderSummary>> GetVisitOrderSummariesAsync(
        Guid visitId,
        Guid? createdByUserId = null,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<OrderingVisitOrderSummary>>([]);
}
