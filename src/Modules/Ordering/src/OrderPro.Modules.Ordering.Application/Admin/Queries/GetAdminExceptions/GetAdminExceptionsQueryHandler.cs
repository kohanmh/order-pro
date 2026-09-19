using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Admin;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminExceptions;

internal sealed class GetAdminExceptionsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminExceptionsQuery, IReadOnlyList<AdminExceptionResponse>>
{
    public async Task<Result<IReadOnlyList<AdminExceptionResponse>>> Handle(
        GetAdminExceptionsQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT TOP (250)
                e.Id,
                e.OrderLineId,
                e.ExceptionType,
                e.Quantity,
                e.Status,
                e.Description,
                e.CreatedAtUtc
            FROM [ordering].OrderExceptions AS e
            ORDER BY e.CreatedAtUtc DESC, e.Id DESC;
            """;

        List<AdminExceptionResponse> rows = (await connection.QueryAsync<AdminExceptionResponse>(sql)).AsList();
        return rows;
    }
}
