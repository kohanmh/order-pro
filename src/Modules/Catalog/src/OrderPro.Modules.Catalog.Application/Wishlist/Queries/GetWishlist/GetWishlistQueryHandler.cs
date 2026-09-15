using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

namespace OrderPro.Modules.Catalog.Application.Wishlist.Queries.GetWishlist;

internal sealed class GetWishlistQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetWishlistQuery, IReadOnlyList<ProductCardResponse>>
{
    public async Task<Result<IReadOnlyList<ProductCardResponse>>> Handle(
        GetWishlistQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string wishSql =
            """
            SELECT ProductId
            FROM [catalog].WishlistItems
            WHERE UserId = @UserId
            ORDER BY CreatedAtUtc DESC;
            """;

        Guid[] ids = (await connection.QueryAsync<Guid>(wishSql, new { request.UserId })).AsList().ToArray();
        IReadOnlyList<ProductCardRow> rows =
            await CatalogProductComposer.LoadActiveByIdsAsync(connection, ids);
        IReadOnlyList<ProductCardResponse> composed =
            await CatalogProductComposer.ComposeAsync(connection, request.UserId, rows);
        var map = composed.ToDictionary(x => x.Id);
        return ids.Where(map.ContainsKey).Select(x => map[x]).ToArray();
    }
}
