using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Engagement.Application.Discounts.Queries;
using OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscountUsages;
using OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminOrderItemDiscounts;

namespace OrderPro.Modules.Engagement.Infrastructure.DiscountUsages.Queries;

internal sealed class DiscountLedgerQueryRepository(IDapperQueryExecutor<EngagementQueryModule> executor) : IDiscountLedgerQueryRepository
{
    public Task<DiscountUsageRow?> GetUsageAsync(Guid id, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                u.Id,
                u.OrderId,
                u.Amount,
                u.CreatedAtUtc,
                u.CustomerId,
                u.DiscountId,
                d.Name AS DiscountName,
                d.Code AS DiscountCode,
                u.PromotionId,
                p.Code AS PromotionCode
            FROM [engagement].DiscountUsages AS u
            LEFT JOIN [engagement].Discounts AS d ON d.Id = u.DiscountId
            LEFT JOIN [engagement].Promotions AS p ON p.Id = u.PromotionId
            WHERE u.Id = @Id;
            """;


        return executor.QuerySingleOrDefaultAsync<DiscountUsageRow>(QueryConsistency.Strong, "engagement.Ledger.Usage", sql, new { Id = id }, cancellationToken);
    }

    public Task<(int TotalCount, IReadOnlyList<DiscountUsageRow> Items)> GetUsagePageAsync(
        string? search, Guid[] customerIds, int page, int pageSize, DateTime? createdFromUtc, DateTime? createdToUtc, CancellationToken cancellationToken)
    {
        const string baseSql =
            """
            FROM [engagement].DiscountUsages AS u
            LEFT JOIN [engagement].Discounts AS d ON d.Id = u.DiscountId
            LEFT JOIN [engagement].Promotions AS p ON p.Id = u.PromotionId
            WHERE (
                    @Search IS NULL
                    OR d.Code LIKE '%' + @Search + '%'
                    OR d.Name LIKE '%' + @Search + '%'
                    OR p.Code LIKE '%' + @Search + '%'
                    OR CONVERT(nvarchar(36), u.Id) LIKE '%' + @Search + '%'
                    OR CONVERT(nvarchar(36), u.OrderId) LIKE '%' + @Search + '%'
                    OR CONVERT(nvarchar(36), u.CustomerId) LIKE '%' + @Search + '%'
                    OR (@HasCustomerMatch = 1 AND u.CustomerId IN @CustomerIds)
                  )
              AND (@CreatedFromUtc IS NULL OR u.CreatedAtUtc >= @CreatedFromUtc)
              AND (@CreatedToUtc IS NULL OR u.CreatedAtUtc <= @CreatedToUtc)
            """;

        string dataSql =
            $"""
            SELECT
                u.Id,
                u.OrderId,
                u.Amount,
                u.CreatedAtUtc,
                u.CustomerId,
                u.DiscountId,
                d.Name AS DiscountName,
                d.Code AS DiscountCode,
                u.PromotionId,
                p.Code AS PromotionCode
            {baseSql}
            ORDER BY u.CreatedAtUtc DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;


        bool hasCustomerMatch = customerIds.Length > 0;
        return executor.QueryPageAsync<DiscountUsageRow>(QueryConsistency.Eventual, "engagement.Ledger.UsagePage",
            $"SELECT COUNT(*) {baseSql};\n{dataSql}",
            new { Search = search, HasCustomerMatch = hasCustomerMatch ? 1 : 0,
                CustomerIds = hasCustomerMatch ? customerIds : [Guid.Empty], CreatedFromUtc = createdFromUtc, CreatedToUtc = createdToUtc, Offset = (page - 1) * pageSize, PageSize = pageSize }, cancellationToken);
    }

    public Task<OrderItemDiscountRow?> GetLineAsync(Guid id, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                oid.Id,
                oid.OrderItemId,
                oid.OrderId,
                oid.DiscountUsageId,
                oid.Amount,
                oid.CreatedAtUtc,
                oid.DiscountId,
                d.Name AS DiscountName,
                d.Code AS DiscountCode
            FROM [engagement].OrderItemDiscounts AS oid
            LEFT JOIN [engagement].Discounts AS d ON d.Id = oid.DiscountId
            WHERE oid.Id = @Id;
            """;


        return executor.QuerySingleOrDefaultAsync<OrderItemDiscountRow>(QueryConsistency.Strong, "engagement.Ledger.Line", sql, new { Id = id }, cancellationToken);
    }

    public Task<(int TotalCount, IReadOnlyList<OrderItemDiscountRow> Items)> GetLinePageAsync(
        string term, int page, int pageSize, DateTime? createdFromUtc, DateTime? createdToUtc, CancellationToken cancellationToken)
    {
        const string baseSql =
            """
            FROM [engagement].OrderItemDiscounts AS oid
            LEFT JOIN [engagement].Discounts AS d ON d.Id = oid.DiscountId
            WHERE (@Search IS NULL OR @Search = ''
               OR CONVERT(nvarchar(36), oid.OrderItemId) LIKE '%' + @Search + '%'
               OR CONVERT(nvarchar(36), oid.OrderId) LIKE '%' + @Search + '%'
               OR d.Code LIKE '%' + @Search + '%'
               OR d.Name LIKE '%' + @Search + '%')
              AND (@CreatedFromUtc IS NULL OR oid.CreatedAtUtc >= @CreatedFromUtc)
              AND (@CreatedToUtc IS NULL OR oid.CreatedAtUtc <= @CreatedToUtc)
            """;

        string dataSql =
            $"""
            SELECT
                oid.Id,
                oid.OrderItemId,
                oid.OrderId,
                oid.DiscountUsageId,
                oid.Amount,
                oid.CreatedAtUtc,
                oid.DiscountId,
                d.Name AS DiscountName,
                d.Code AS DiscountCode
            {baseSql}
            ORDER BY oid.CreatedAtUtc DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;


        return executor.QueryPageAsync<OrderItemDiscountRow>(QueryConsistency.Eventual, "engagement.Ledger.LinePage",
            $"SELECT COUNT(*) {baseSql};\n{dataSql}", new { Search = term, CreatedFromUtc = createdFromUtc, CreatedToUtc = createdToUtc, Offset = (page - 1) * pageSize, PageSize = pageSize }, cancellationToken);
    }
}