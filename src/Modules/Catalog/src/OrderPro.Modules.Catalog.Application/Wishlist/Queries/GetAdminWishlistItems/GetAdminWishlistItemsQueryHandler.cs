using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Catalog.Application.Wishlist.Queries.GetAdminWishlistItems;

internal sealed class GetAdminWishlistItemsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IUserDirectoryClient users)
    : IQueryHandler<GetAdminWishlistItemsQuery, PaginatedResult<WishlistItemAdminResponse>>
{
    public async Task<Result<PaginatedResult<WishlistItemAdminResponse>>> Handle(
        GetAdminWishlistItemsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        Guid? userId = request.UserId is Guid uid && uid != Guid.Empty ? uid : null;
        Guid? productId = request.ProductId is Guid pid && pid != Guid.Empty ? pid : null;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string baseSql =
            """
            FROM [catalog].WishlistItems AS w
            LEFT JOIN [catalog].Products AS p ON p.Id = w.ProductId
            WHERE
                (@UserId IS NULL OR w.UserId = @UserId)
                AND (@ProductId IS NULL OR w.ProductId = @ProductId)
                AND (
                    @Search IS NULL
                    OR @Search = ''
                    OR CONVERT(nvarchar(36), w.UserId) LIKE '%' + @Search + '%'
                    OR CONVERT(nvarchar(36), w.ProductId) LIKE '%' + @Search + '%'
                    OR LOWER(p.Name) LIKE '%' + LOWER(@Search) + '%'
                )
            """;

        var filter = new
        {
            UserId = userId,
            ProductId = productId,
            Search = term,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(*) {baseSql};", filter, cancellationToken: cancellationToken));
        string dataSql =
            $"""
            SELECT
                w.Id,
                w.UserId,
                w.ProductId,
                w.CreatedAtUtc,
                p.Name AS ProductName
            {baseSql}
            ORDER BY w.CreatedAtUtc DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<WishlistItemRow> rows = (await connection.QueryAsync<WishlistItemRow>(new CommandDefinition(dataSql, filter, cancellationToken: cancellationToken))).AsList();
        if (rows.Count == 0)
        {
            return new PaginatedResult<WishlistItemAdminResponse>([], page, pageSize, totalCount);
        }

        Guid[] userIds = [.. rows.Select(r => r.UserId).Distinct()];
        IReadOnlyDictionary<Guid, string> userNames = await users.GetUserNamesAsync(
            userIds,
            request.AccessToken,
            cancellationToken);

        var items = rows
            .Select(r => new WishlistItemAdminResponse(
                r.Id,
                r.CreatedAtUtc,
                new WishlistNamedRef(r.UserId, userNames.GetValueOrDefault(r.UserId) ?? string.Empty),
                new WishlistNamedRef(r.ProductId, r.ProductName ?? string.Empty)))
            .ToList();

        return new PaginatedResult<WishlistItemAdminResponse>(items, page, pageSize, totalCount);
    }

    private sealed record WishlistItemRow(
        Guid Id,
        Guid UserId,
        Guid ProductId,
        DateTime CreatedAtUtc,
        string? ProductName);
}
