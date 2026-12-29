using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Wishlist.Queries;
using OrderPro.Modules.Catalog.Application.Wishlist.Queries.GetAdminWishlistItems;
using OrderPro.Modules.Identity.PublicApi;
using static OrderPro.Modules.Catalog.Application.Wishlist.Queries.GetAdminWishlistItems.GetAdminWishlistItemsQueryHandler;

namespace OrderPro.Modules.Catalog.UnitTests.Wishlist;

public sealed class AdminWishlistDirectoryTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Looks_up_distinct_users_in_one_batch_and_preserves_wishlist_order(bool empty)
    {
        var known = Guid.NewGuid();
        var missing = Guid.NewGuid();
        List<WishlistItemRow> rows = empty ? [] :
        [
            new(Guid.NewGuid(), known, Guid.NewGuid(), DateTime.UnixEpoch, "First"),
            new(Guid.NewGuid(), missing, Guid.NewGuid(), DateTime.UnixEpoch, "Second"),
            new(Guid.NewGuid(), known, Guid.NewGuid(), DateTime.UnixEpoch, "Third")
        ];

        CancellationToken token = TestContext.Current.CancellationToken;
        var identity = new Directory(known, missing, token);
        var handler = new GetAdminWishlistItemsQueryHandler(new Wishlist(rows), identity);
        Result<PaginatedResult<WishlistItemAdminResponse>> result =
            await handler.Handle(new GetAdminWishlistItemsQuery(1, 25), token);

        Assert.True(result.IsSuccess);
        Assert.Equal(rows.Select(row => row.Id), result.Value.Items.Select(item => item.Id));
        Assert.Equal(rows.Select(row => row.UserId == known ? "First Last" : string.Empty),
            result.Value.Items.Select(item => item.User.Name));
        Assert.Equal(empty ? 0 : 1, identity.Calls);
    }

    private sealed class Directory(Guid known, Guid missing, CancellationToken token) : IIdentityApi
    {
        public int Calls { get; private set; }

        public Task<IReadOnlyDictionary<Guid, IdentityUserLookup>> GetUsersByIdsAsync(
            IReadOnlyList<Guid> userIds, CancellationToken cancellationToken = default)
        {
            Calls++;
            Assert.Equal(new[] { known, missing }, userIds);
            Assert.Equal(token, cancellationToken);
            return Task.FromResult<IReadOnlyDictionary<Guid, IdentityUserLookup>>(
                new Dictionary<Guid, IdentityUserLookup> { [known] = new(known, "First", "Last", "") });
        }

        public Task<Result<IdentityProductCategoryGrant>> GetUserProductCategoryGrantAsync(
            Guid userId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class Wishlist(List<WishlistItemRow> rows) : IWishlistQueryRepository
    {
        public Task<(int TotalCount, List<WishlistItemRow> Items)> GetAdminWishlistItemsAsync(
            string? search, Guid[] matchedUserIds, Guid? userId, Guid? productId, int page, int pageSize,
            CancellationToken cancellationToken) => Task.FromResult((rows.Count, rows));

        public Task<Guid[]> LoadWishlistIdsAsync(Guid userId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
