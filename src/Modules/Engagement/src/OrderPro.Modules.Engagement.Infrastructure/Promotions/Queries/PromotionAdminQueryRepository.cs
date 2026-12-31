using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Engagement.Application.Promotions.Queries;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetAdminPromotions;

namespace OrderPro.Modules.Engagement.Infrastructure.Promotions.Queries;

internal sealed class PromotionAdminQueryRepository(IDapperQueryExecutor<EngagementQueryModule> executor) : IPromotionAdminQueryRepository
{
    public Task<PromotionAdminRow?> GetDetailAsync(Guid id, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT p.Id, p.Code, p.ValueKind, p.Value, p.MinimumAmount, p.UsageLimit, p.ReservedUses,
                   p.CommittedUses, p.Budget, p.ReservedBudget, p.CommittedBudget, p.StartsAtUtc,
                   p.EndsAtUtc, p.IsActive, p.RowVersion
            FROM [engagement].Promotions AS p
            WHERE p.Id = @Id;
            """;

        return executor.QuerySingleOrDefaultAsync<PromotionAdminRow>(QueryConsistency.Strong, "engagement.Promotion.Detail", sql, new { Id = id }, cancellationToken);
    }

    public Task<(int TotalCount, IReadOnlyList<PromotionAdminRow> Items)> GetPageAsync(string term, int page, int pageSize, CancellationToken cancellationToken)
    {
        const string baseSql =
            """
            FROM [engagement].Promotions AS p
            WHERE @Search IS NULL OR @Search = '' OR p.Code LIKE '%' + @Search + '%'
            """;


        string dataSql =
            $"""
            SELECT p.Id, p.Code, p.ValueKind, p.Value, p.MinimumAmount, p.UsageLimit, p.ReservedUses,
                   p.CommittedUses, p.Budget, p.ReservedBudget, p.CommittedBudget, p.StartsAtUtc,
                   p.EndsAtUtc, p.IsActive, p.RowVersion
            {baseSql}
            ORDER BY p.StartsAtUtc DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;


        return executor.QueryPageAsync<PromotionAdminRow>(QueryConsistency.Eventual, "engagement.Promotion.Page",
            $"SELECT COUNT(*) {baseSql};\n{dataSql}", new { Search = term, Offset = (page - 1) * pageSize, PageSize = pageSize }, cancellationToken);
    }
}