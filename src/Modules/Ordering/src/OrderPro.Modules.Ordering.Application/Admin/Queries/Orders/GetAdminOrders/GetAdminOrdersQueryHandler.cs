using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Admin;
using OrderPro.Modules.Ordering.Domain.Orders;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminOrders;

internal sealed class GetAdminOrdersQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminOrdersQuery, PaginatedResult<AdminOrderListItemResponse>>
{
    public async Task<Result<PaginatedResult<AdminOrderListItemResponse>>> Handle(
        GetAdminOrdersQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        int page = request.Page < 1 ? 1 : request.Page;
        int pageSize = request.PageSize < 1 ? 10 : request.PageSize;
        string? status = null;
        if (!string.IsNullOrWhiteSpace(request.Status)
            && OrderStatusParser.TryParse(request.Status, out OrderStatus parsed))
        {
            status = parsed.ToString();
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string baseSql =
            """
            FROM [ordering].Orders AS o
            WHERE (@CustomerId IS NULL OR o.CustomerId = @CustomerId)
              AND (@Status IS NULL OR o.Status = @Status)
            """;

        var filter = new { request.CustomerId, Status = status };
        string countSql = $"SELECT COUNT(*) {baseSql};";
        int totalCount = await connection.ExecuteScalarAsync<int>(countSql, filter);

        string dataSql =
            $"""
            SELECT
                o.Id,
                o.CustomerId,
                o.UserId,
                o.CustomerNameSnapshot AS Customer,
                o.StoreNameSnapshot AS Store,
                o.Status,
                o.SubtotalMinorUnits,
                o.DiscountMinorUnits,
                o.TaxMinorUnits,
                o.TotalMinorUnits,
                o.Currency,
                o.CreatedAtUtc
            {baseSql}
            ORDER BY o.CreatedAtUtc DESC, o.Id DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        var parameters = new
        {
            request.CustomerId,
            Status = status,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        List<AdminOrderListItemResponse> items =
            (await connection.QueryAsync<AdminOrderListItemResponse>(dataSql, parameters)).AsList();
        return new PaginatedResult<AdminOrderListItemResponse>(items, page, pageSize, totalCount);
    }
}
