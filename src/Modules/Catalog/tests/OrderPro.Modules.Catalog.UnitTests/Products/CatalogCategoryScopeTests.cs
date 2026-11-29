using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

namespace OrderPro.Modules.Catalog.UnitTests.Products;

public sealed class CatalogCategoryScopeTests
{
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
}
