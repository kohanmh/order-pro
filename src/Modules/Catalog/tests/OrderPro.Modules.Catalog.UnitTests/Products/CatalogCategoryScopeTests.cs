using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

namespace OrderPro.Modules.Catalog.UnitTests.Products;

public sealed class CatalogCategoryScopeTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Unrestricted_scope_does_not_read_categories(bool anonymous)
    {
        Guid userId = anonymous ? Guid.Empty : Guid.NewGuid();
        var access = new FixedAccess(new ProductCategoryGrant(false, []));

        Result<HashSet<Guid>?> result = await UserCategoryScope.ExpandAsync(
            access, new ThrowingProductCards(), userId, TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value);
        Assert.True(UserCategoryScope.Allows(result.Value, []));
        Assert.Equal(anonymous ? 0 : 1, access.Calls);
    }

    [Fact]
    public async Task Failed_grant_denies_all_categories_without_reading_the_tree()
    {
        var access = new FixedAccess(Result.Failure<ProductCategoryGrant>(
            Error.Problem("Identity.Unavailable", "Grant lookup failed.")));

        Result<HashSet<Guid>?> result = await UserCategoryScope.ExpandAsync(
            access, new ThrowingProductCards(), Guid.NewGuid(), TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Empty(Assert.IsType<HashSet<Guid>>(result.Value));
        Assert.False(UserCategoryScope.Allows(result.Value, [Guid.NewGuid()]));
    }

    [Fact]
    public async Task Restricted_empty_grant_stays_empty_and_reads_the_tree_once()
    {
        int reads = 0;
        CancellationToken token = TestContext.Current.CancellationToken;
        var repository = new ThrowingProductCards(cancellationToken =>
        {
            Assert.Equal(token, cancellationToken);
            reads++;
            return Task.FromResult<IReadOnlyList<CategoryTreeRow>>([new(Guid.NewGuid(), null, "other")]);
        });

        Result<HashSet<Guid>?> result = await UserCategoryScope.ExpandAsync(
            new FixedAccess(new ProductCategoryGrant(true, [])), repository, Guid.NewGuid(), token);

        Assert.True(result.IsSuccess);
        Assert.Empty(Assert.IsType<HashSet<Guid>>(result.Value));
        Assert.False(UserCategoryScope.Allows(result.Value, [Guid.NewGuid()]));
        Assert.Equal(1, reads);
    }

    [Fact]
    public async Task Tree_read_failure_propagates()
    {
        var failure = new InvalidOperationException("Category tree read failed.");
        var repository = new ThrowingProductCards(_ => throw failure);
        InvalidOperationException exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            UserCategoryScope.ExpandAsync(new FixedAccess(new ProductCategoryGrant(true, [Guid.NewGuid()])),
                repository, Guid.NewGuid(), TestContext.Current.CancellationToken));

        Assert.Same(failure, exception);
    }

    [Fact]
    public async Task Tree_read_receives_cancellation_and_does_not_return_a_grant()
    {
        using var cancellation = new CancellationTokenSource();
        var repository = new ThrowingProductCards(async token =>
        {
            Assert.Equal(cancellation.Token, token);
            await cancellation.CancelAsync();
            token.ThrowIfCancellationRequested();
            return [];
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            UserCategoryScope.ExpandAsync(new FixedAccess(new ProductCategoryGrant(true, [Guid.NewGuid()])),
                repository, Guid.NewGuid(), cancellation.Token));
    }

    [Fact]
    public void Selected_category_uses_active_tree_but_user_grant_expands_through_inactive_nodes()
    {
        var root = Guid.NewGuid();
        var active = Guid.NewGuid();
        var inactive = Guid.NewGuid();
        var hiddenChild = Guid.NewGuid();
        CategoryTreeRow[] tree =
        [
            new(root, null, "root", true),
            new(active, root, "active", true),
            new(inactive, root, "inactive", false),
            new(hiddenChild, inactive, "hidden-child", true)
        ];

        HashSet<Guid> selected = CatalogProductComposer.Descendants(
            [.. tree.Where(category => category.IsActive)], "root");
        HashSet<Guid> userGrant = UserCategoryScope.Expand(tree, [root]);

        Assert.Equal(2, selected.Count);
        Assert.Contains(root, selected);
        Assert.Contains(active, selected);
        Assert.DoesNotContain(inactive, selected);
        Assert.DoesNotContain(hiddenChild, selected);
        Assert.Equal(4, userGrant.Count);
        Assert.Empty(CatalogProductComposer.Descendants(
            [.. tree.Where(category => category.IsActive)], "inactive"));
    }

    internal sealed class FixedAccess(Result<ProductCategoryGrant> grant) : IUserProductAccess
    {
        public int Calls { get; private set; }

        public Task<Result<ProductCategoryGrant>> GetAsync(Guid userId, CancellationToken cancellationToken)
        {
            Calls++;
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(grant);
        }
    }
}
