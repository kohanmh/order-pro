using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Ordering;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminOrderItemDiscounts;

internal sealed class GetAdminOrderItemDiscountsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IOrderingClient ordering)
    : IQueryHandler<GetAdminOrderItemDiscountsQuery, PaginatedResult<OrderItemGetAdminDiscountsResponse>>
{
    public async Task<Result<PaginatedResult<OrderItemGetAdminDiscountsResponse>>> Handle(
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
            WHERE (@Search IS NULL OR @Search = ''
               OR CONVERT(nvarchar(36), oid.OrderItemId) LIKE '%' + @Search + '%'
               OR CONVERT(nvarchar(36), oid.OrderId) LIKE '%' + @Search + '%'
               OR d.Code LIKE '%' + @Search + '%'
               OR d.Name LIKE '%' + @Search + '%')
              AND (@CreatedFromUtc IS NULL OR oid.CreatedAtUtc >= @CreatedFromUtc)
              AND (@CreatedToUtc IS NULL OR oid.CreatedAtUtc <= @CreatedToUtc)
            """;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            $"SELECT COUNT(*) {baseSql};",
            new { Search = term, CreatedFromUtc = request.CreatedFromUtc, CreatedToUtc = request.CreatedToUtc }, cancellationToken: cancellationToken));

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

        List<OrderItemDiscountRow> rows = (await connection.QueryAsync<OrderItemDiscountRow>(new CommandDefinition(
            dataSql,
            new { Search = term, CreatedFromUtc = request.CreatedFromUtc, CreatedToUtc = request.CreatedToUtc, Offset = (page - 1) * pageSize, PageSize = pageSize }, cancellationToken: cancellationToken))).AsList();

        Guid[] orderItemIds = [.. rows.Select(row => row.OrderItemId).Distinct()];
        IReadOnlyDictionary<Guid, OrderItemSnapshot> orderItems = await ordering.GetOrderItemsAsync(
            orderItemIds,
            request.AccessToken,
            cancellationToken);

        var items = rows.Select(row => OrderItemDiscountAdminMapping.Map(row, orderItems)).ToList();
        return new PaginatedResult<OrderItemGetAdminDiscountsResponse>(items, page, pageSize, totalCount);
    }
}

