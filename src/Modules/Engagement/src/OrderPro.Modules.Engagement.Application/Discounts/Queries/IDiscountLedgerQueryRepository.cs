using OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscountUsages;
using OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminOrderItemDiscounts;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries;

internal interface IDiscountLedgerQueryRepository : IQueryRepository
{
    Task<DiscountUsageRow?> GetUsageAsync(Guid id, CancellationToken cancellationToken);
    Task<(int TotalCount, IReadOnlyList<DiscountUsageRow> Items)> GetUsagePageAsync(string? search, Guid[] customerIds, int page, int pageSize, DateTime? createdFromUtc, DateTime? createdToUtc, CancellationToken cancellationToken);
    Task<OrderItemDiscountRow?> GetLineAsync(Guid id, CancellationToken cancellationToken);
    Task<(int TotalCount, IReadOnlyList<OrderItemDiscountRow> Items)> GetLinePageAsync(string term, int page, int pageSize, DateTime? createdFromUtc, DateTime? createdToUtc, CancellationToken cancellationToken);
}