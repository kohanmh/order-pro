using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscountUsages;

internal sealed class GetAdminDiscountUsagesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminDiscountUsagesQuery, PaginatedResult<DiscountUsageAdminResponse>>
{
    public async Task<Result<PaginatedResult<DiscountUsageAdminResponse>>> Handle(
        GetAdminDiscountUsagesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PricingPaging.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        const string baseSql =
            """
            FROM [engagement].DiscountUsages AS u
            LEFT JOIN [engagement].Discounts AS d ON d.Id = u.DiscountId
            WHERE @Search IS NULL OR @Search = ''
               OR u.Description LIKE '%' + @Search + '%'
               OR d.Code LIKE '%' + @Search + '%'
               OR d.Name LIKE '%' + @Search + '%'
            """;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        int totalCount = await connection.ExecuteScalarAsync<int>(
            $"SELECT COUNT(*) {baseSql};",
            new { Search = term });

        string dataSql =
            $"""
            SELECT u.Id, u.PromotionId, u.DiscountId, u.OrderId, u.CustomerId, u.Amount,
                   u.Description, u.CreatedBy, u.CreatedAtUtc,
                   d.Code AS DiscountCode, d.Name AS DiscountName
            {baseSql}
            ORDER BY u.CreatedAtUtc DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<DiscountUsageAdminResponse> items = (await connection.QueryAsync<DiscountUsageAdminResponse>(
            dataSql,
            new { Search = term, Offset = (page - 1) * pageSize, PageSize = pageSize })).AsList();
        return new PaginatedResult<DiscountUsageAdminResponse>(items, page, pageSize, totalCount);
    }
}
