using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminOrderItemDiscounts;

internal sealed class GetAdminOrderItemDiscountsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminOrderItemDiscountsQuery, PaginatedResult<OrderItemDiscountAdminResponse>>
{
    public async Task<Result<PaginatedResult<OrderItemDiscountAdminResponse>>> Handle(
        GetAdminOrderItemDiscountsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PricingPaging.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        const string baseSql =
            """
            FROM [engagement].OrderItemDiscounts AS d
            WHERE @Search IS NULL OR @Search = ''
               OR CONVERT(nvarchar(36), d.OrderItemId) LIKE '%' + @Search + '%'
               OR CONVERT(nvarchar(36), d.OrderId) LIKE '%' + @Search + '%'
            """;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        int totalCount = await connection.ExecuteScalarAsync<int>(
            $"SELECT COUNT(*) {baseSql};",
            new { Search = term });

        string dataSql =
            $"""
            SELECT d.Id, d.OrderItemId, d.OrderId, d.PromotionId, d.DiscountId, d.DiscountUsageId,
                   d.Amount, d.CreatedAtUtc
            {baseSql}
            ORDER BY d.CreatedAtUtc DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<OrderItemDiscountAdminResponse> items =
            (await connection.QueryAsync<OrderItemDiscountAdminResponse>(
                dataSql,
                new { Search = term, Offset = (page - 1) * pageSize, PageSize = pageSize })).AsList();
        return new PaginatedResult<OrderItemDiscountAdminResponse>(items, page, pageSize, totalCount);
    }
}
