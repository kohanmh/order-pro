using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Customers;
using OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscountUsages;

internal sealed class GetAdminDiscountUsagesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICustomersClient customers)
    : IQueryHandler<GetAdminDiscountUsagesQuery, PaginatedResult<DiscountUsageAdminResponse>>
{
    public async Task<Result<PaginatedResult<DiscountUsageAdminResponse>>> Handle(
        GetAdminDiscountUsagesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        const string baseSql =
            """
            FROM [engagement].DiscountUsages AS u
            LEFT JOIN [engagement].Discounts AS d ON d.Id = u.DiscountId
            LEFT JOIN [engagement].Promotions AS p ON p.Id = u.PromotionId
            WHERE @Search IS NULL OR @Search = ''
               OR d.Code LIKE '%' + @Search + '%'
               OR d.Name LIKE '%' + @Search + '%'
               OR p.Code LIKE '%' + @Search + '%'
            """;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            $"SELECT COUNT(*) {baseSql};",
            new { Search = term }, cancellationToken: cancellationToken));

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

        List<DiscountUsageRow> rows = (await connection.QueryAsync<DiscountUsageRow>(new CommandDefinition(
            dataSql,
            new { Search = term, Offset = (page - 1) * pageSize, PageSize = pageSize }, cancellationToken: cancellationToken))).AsList();

        Guid[] customerIds = [.. rows.Select(row => row.CustomerId).Distinct()];
        IReadOnlyDictionary<Guid, string> customerNames = await customers.GetCustomerNamesAsync(
            customerIds,
            request.AccessToken,
            cancellationToken);

        var items = rows.Select(row => DiscountUsageAdminMapping.Map(row, customerNames)).ToList();
        return new PaginatedResult<DiscountUsageAdminResponse>(items, page, pageSize, totalCount);
    }
}
