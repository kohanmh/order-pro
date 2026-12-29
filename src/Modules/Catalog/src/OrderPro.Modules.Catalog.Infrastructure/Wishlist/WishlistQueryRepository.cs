using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Application.Wishlist.Queries;
using OrderPro.Modules.Catalog.Application.Wishlist.Queries.GetAdminWishlistItems;

namespace OrderPro.Modules.Catalog.Infrastructure.Wishlist;

internal sealed class WishlistQueryRepository(IDapperQueryExecutor<CatalogQueryModule> executor) : IWishlistQueryRepository
{
    public async Task<(int TotalCount, List<GetAdminWishlistItemsQueryHandler.WishlistItemRow> Items)> GetAdminWishlistItemsAsync(string? search, Guid[] matchedUserIds, Guid? userId, Guid? productId, int page, int pageSize, CancellationToken cancellationToken)
    {
        const string baseSql =
            """
            FROM [catalog].WishlistItems AS w
            LEFT JOIN [catalog].Products AS p ON p.Id = w.ProductId
            WHERE
                (@UserId IS NULL OR w.UserId = @UserId)
                AND (@ProductId IS NULL OR w.ProductId = @ProductId)
                AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), w.UserId) LIKE '%' + @Search + '%'
                    OR CONVERT(nvarchar(36), w.ProductId) LIKE '%' + @Search + '%'
                    OR LOWER(p.Name) LIKE '%' + LOWER(@Search) + '%'
                    OR (@HasUserMatch = 1 AND w.UserId IN @UserIds)
                )
            """;

        bool hasUserMatch = matchedUserIds.Length > 0;
        var filter = new
        {
            UserId = userId,
            ProductId = productId,
            Search = search,
            HasUserMatch = hasUserMatch ? 1 : 0,
            UserIds = hasUserMatch ? matchedUserIds : [Guid.Empty],
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        string dataSql =
            $"""
            SELECT
                w.[Id] AS {nameof(GetAdminWishlistItemsQueryHandler.WishlistItemRow.Id)},
                w.[UserId] AS {nameof(GetAdminWishlistItemsQueryHandler.WishlistItemRow.UserId)},
                w.[ProductId] AS {nameof(GetAdminWishlistItemsQueryHandler.WishlistItemRow.ProductId)},
                w.[CreatedAtUtc] AS {nameof(GetAdminWishlistItemsQueryHandler.WishlistItemRow.CreatedAtUtc)},
                p.[Name] AS {nameof(GetAdminWishlistItemsQueryHandler.WishlistItemRow.ProductName)}
            {baseSql}
            ORDER BY w.CreatedAtUtc DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        (int totalCount, IReadOnlyList<GetAdminWishlistItemsQueryHandler.WishlistItemRow> items) = await executor.QueryPageAsync<GetAdminWishlistItemsQueryHandler.WishlistItemRow>(
            QueryConsistency.Eventual, "catalog.GetAdminWishlistItems", $"SELECT COUNT(*) {baseSql};" + dataSql, filter, cancellationToken);
        var rows = items.ToList();

        return (totalCount, rows);
    }

    public async Task<Guid[]> LoadWishlistIdsAsync(Guid userId, CancellationToken cancellationToken)
    {
        const string wishSql =
            """
            SELECT
                [ProductId]
            FROM [catalog].WishlistItems
            WHERE [UserId] = @UserId
            ORDER BY [CreatedAtUtc] DESC;
            """;

        return (await executor.QueryAsync<Guid>(QueryConsistency.Eventual, "catalog.Wishlist.Ids", wishSql,
            new { UserId = userId }, cancellationToken)).ToArray();
    }
}
