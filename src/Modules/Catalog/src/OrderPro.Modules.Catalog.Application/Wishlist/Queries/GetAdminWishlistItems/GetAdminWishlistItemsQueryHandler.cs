using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Identity.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Wishlist.Queries.GetAdminWishlistItems;

internal sealed class GetAdminWishlistItemsQueryHandler(
    IWishlistQueryRepository repository,
    IIdentityUserDirectoryApi identity)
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
        string? search = term.Length == 0 ? null : term;

        Guid[] matchedUserIds = [];
        if (search is not null)
        {
            matchedUserIds =
            [
                .. (await identity.SearchUserIdsAsync(search, cancellationToken))
                    .Where(id => id != Guid.Empty)
                    .Distinct()
            ];
        }


        (int totalCount, List<WishlistItemRow> rows) = await repository.GetAdminWishlistItemsAsync(search, matchedUserIds, userId, productId, page, pageSize, cancellationToken);
        if (rows.Count == 0)
        {
            return new PaginatedResult<WishlistItemAdminResponse>([], page, pageSize, totalCount);
        }

        Guid[] userIds = [.. rows.Select(row => row.UserId).Where(id => id != Guid.Empty).Distinct()];
        IReadOnlyDictionary<Guid, IdentityUserLookup> profiles = userIds.Length == 0
            ? new Dictionary<Guid, IdentityUserLookup>()
            : await identity.GetUsersByIdsAsync(userIds, cancellationToken);

        var items = rows
            .Select(r => new WishlistItemAdminResponse(
                r.Id,
                r.CreatedAtUtc,
                new WishlistNamedRef(r.UserId, profiles.TryGetValue(r.UserId, out IdentityUserLookup? user)
                    ? $"{user.FirstName} {user.LastName}".Trim()
                    : string.Empty),
                new WishlistNamedRef(r.ProductId, r.ProductName ?? string.Empty)))
            .ToList();

        return new PaginatedResult<WishlistItemAdminResponse>(items, page, pageSize, totalCount);
    }

    internal sealed record WishlistItemRow(
        Guid Id,
        Guid UserId,
        Guid ProductId,
        DateTime CreatedAtUtc,
        string? ProductName);
}
