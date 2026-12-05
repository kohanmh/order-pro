using OrderPro.Modules.Ordering.Domain;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminExceptions;

internal sealed class GetAdminExceptionsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminExceptionsQuery, PaginatedResult<AdminExceptionResponse>>
{
    public async Task<Result<PaginatedResult<AdminExceptionResponse>>> Handle(
        GetAdminExceptionsQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        (int page, int pageSize, _) = PagingNormalizer.Normalize(request.Page, request.PageSize, "");
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        int totalCount = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition("SELECT COUNT(*) FROM [ordering].OrderExceptions;", cancellationToken: cancellationToken));
        const string sql =
            """
            SELECT
                e.Id,
                e.OrderLineId,
                e.ExceptionType,
                e.Quantity,
                e.Status,
                e.Description,
                e.CreatedAtUtc
            FROM [ordering].OrderExceptions AS e
            ORDER BY e.CreatedAtUtc DESC, e.Id DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;
        List<AdminExceptionResponse> rows = (await connection.QueryAsync<AdminExceptionResponse>(
            new CommandDefinition(sql,
            new { Offset = (page - 1) * pageSize, PageSize = pageSize }, cancellationToken: cancellationToken))).AsList();
        List<AdminExceptionResponse> items =
        [
            .. rows.Select(row => row with { Status = OrderingStatusDisplay.OrderException(row.Status) })
        ];
        return new PaginatedResult<AdminExceptionResponse>(items, page, pageSize, totalCount);
    }
}
