using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.PublicApi;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartQuantitySnapshot;

internal sealed class GetCartQuantitySnapshotQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetCartQuantitySnapshotQuery, PromotionCartQuantitySnapshot>
{
    public async Task<Result<PromotionCartQuantitySnapshot>> Handle(
        GetCartQuantitySnapshotQuery request,
        CancellationToken cancellationToken)
    {
        if (request.ActorUserId == Guid.Empty)
        {
            return Result.Failure<PromotionCartQuantitySnapshot>(OrderingErrors.ActorRequired);
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT TOP (1)
                c.[Id] AS CartId
            FROM [ordering].[Carts] AS c
            WHERE c.[UserId] = @ActorUserId
              AND c.[CustomerId] = @CustomerId
              AND c.[StoreId] = @StoreId
              AND (@CartId IS NULL OR c.[Id] = @CartId)
            ORDER BY c.[UpdatedAtUtc] DESC, c.[Id] DESC;

            SELECT
                i.[ProductId] AS ProductId,
                i.[VendorId] AS VendorId,
                i.[Quantity] AS Quantity,
                i.[UnitPriceMinorUnits] AS UnitPriceMinorUnits
            FROM [ordering].[CartItems] AS i
            INNER JOIN [ordering].[Carts] AS c ON c.[Id] = i.[CartId]
            WHERE c.[UserId] = @ActorUserId
              AND c.[CustomerId] = @CustomerId
              AND c.[StoreId] = @StoreId
              AND c.[Id] = (
                    SELECT TOP (1) latest.[Id]
                    FROM [ordering].[Carts] AS latest
                    WHERE latest.[UserId] = @ActorUserId
                      AND latest.[CustomerId] = @CustomerId
                      AND latest.[StoreId] = @StoreId
                      AND (@CartId IS NULL OR latest.[Id] = @CartId)
                    ORDER BY latest.[UpdatedAtUtc] DESC, latest.[Id] DESC
              )
            ORDER BY i.[Id];
            """;

        await using SqlMapper.GridReader grid = await connection.QueryMultipleAsync(
            new CommandDefinition(
                sql,
                new
                {
                    request.ActorUserId,
                    request.CustomerId,
                    request.StoreId,
                    CartId = request.CartId is Guid cartId && cartId != Guid.Empty ? cartId : (Guid?)null
                },
                cancellationToken: cancellationToken));

        Guid? foundCartId = await grid.ReadSingleOrDefaultAsync<Guid?>();
        PromotionCartQuantityLine[] lines = [.. await grid.ReadAsync<PromotionCartQuantityLine>()];
        if (request.CartId is Guid requested && requested != Guid.Empty && foundCartId is null)
        {
            return Result.Failure<PromotionCartQuantitySnapshot>(CartErrors.NotFound(requested));
        }

        return new PromotionCartQuantitySnapshot(foundCartId, lines);
    }
}
