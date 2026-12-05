using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.Carts;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartCount;

internal sealed class GetCartCountQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetCartCountQuery, CartCountResponse>
{
    public async Task<Result<CartCountResponse>> Handle(
        GetCartCountQuery request,
        CancellationToken cancellationToken)
    {
        if (request.ActorUserId == Guid.Empty)
        {
            return Result.Failure<CartCountResponse>(OrderingErrors.ActorRequired);
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string existsSql =
            """
            SELECT CASE WHEN EXISTS (
                SELECT 1 FROM [ordering].Carts
                WHERE Id = @CartId AND UserId = @ActorUserId
            ) THEN 1 ELSE 0 END;
            """;

        int exists = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            existsSql,
            new { request.CartId, request.ActorUserId }, cancellationToken: cancellationToken));

        if (exists == 0)
        {
            return Result.Failure<CartCountResponse>(CartErrors.NotFound(request.CartId));
        }

        const string sql =
            """
            SELECT
                COUNT(*) AS LineCount,
                ISNULL(SUM(Quantity), 0) AS TotalQuantity
            FROM [ordering].CartItems
            WHERE CartId = @CartId;
            """;

        CartCountResponse row = await connection.QuerySingleAsync<CartCountResponse>(new CommandDefinition(sql, new { request.CartId }, cancellationToken: cancellationToken));
        return row;
    }
}
