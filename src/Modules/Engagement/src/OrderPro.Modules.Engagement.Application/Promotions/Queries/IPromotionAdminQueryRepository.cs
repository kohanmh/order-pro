using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetAdminPromotions;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries;

internal interface IPromotionAdminQueryRepository : IQueryRepository
{
    Task<PromotionAdminRow?> GetDetailAsync(Guid id, CancellationToken cancellationToken);
    Task<(int TotalCount, IReadOnlyList<PromotionAdminRow> Items)> GetPageAsync(string term, int page, int pageSize, CancellationToken cancellationToken);
}