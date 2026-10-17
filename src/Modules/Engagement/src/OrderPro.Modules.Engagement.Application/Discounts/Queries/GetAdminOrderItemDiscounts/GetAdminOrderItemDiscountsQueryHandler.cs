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
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        const string baseSql =
            """
            FROM [engagement].OrderItemDiscounts AS oid
            LEFT JOIN [engagement].Discounts AS d ON d.Id = oid.DiscountId
            WHERE @Search IS NULL OR @Search = ''
               OR CONVERT(nvarchar(36), oid.OrderItemId) LIKE '%' + @Search + '%'
               OR CONVERT(nvarchar(36), oid.OrderId) LIKE '%' + @Search + '%'
               OR d.Code LIKE '%' + @Search + '%'
               OR d.Name LIKE '%' + @Search + '%'
            """;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        int totalCount = await connection.ExecuteScalarAsync<int>(
            $"SELECT COUNT(*) {baseSql};",
            new { Search = term });

        string dataSql =
            $"""
            SELECT oid.Id, oid.OrderItemId, oid.OrderId, oid.PromotionId, oid.DiscountId, oid.DiscountUsageId,
                   oid.Amount, oid.CreatedAtUtc, d.Code AS DiscountCode, d.Name AS DiscountName
            {baseSql}
            ORDER BY oid.CreatedAtUtc DESC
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
