using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Catalog.Application.Wishlist.Queries.GetAdminWishlistItems;

internal sealed class GetAdminWishlistItemsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminWishlistItemsQuery, PaginatedResult<WishlistItemAdminResponse>>
{
    public async Task<Result<PaginatedResult<WishlistItemAdminResponse>>> Handle(
        GetAdminWishlistItemsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = CatalogPaging.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string baseSql =
            """
            FROM [catalog].WishlistItems AS w
            WHERE
                (@UserId IS NULL OR w.UserId = @UserId)
                AND (@ProductId IS NULL OR w.ProductId = @ProductId)
                AND (
                    @Search IS NULL
                    OR @Search = ''
                    OR CONVERT(nvarchar(36), w.UserId) LIKE '%' + @Search + '%'
                    OR CONVERT(nvarchar(36), w.ProductId) LIKE '%' + @Search + '%'
                )
            """;

        var filter = new
        {
            request.UserId,
            request.ProductId,
            Search = term,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        int totalCount = await connection.ExecuteScalarAsync<int>($"SELECT COUNT(*) {baseSql};", filter);
        string dataSql =
            $"""
            SELECT w.Id, w.UserId, w.ProductId, w.CreatedAtUtc
            {baseSql}
            ORDER BY w.CreatedAtUtc DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<WishlistItemAdminResponse> items =
            (await connection.QueryAsync<WishlistItemAdminResponse>(dataSql, filter)).AsList();

        return new PaginatedResult<WishlistItemAdminResponse>(items, page, pageSize, totalCount);
    }
}
