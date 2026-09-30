using OrderPro.Modules.Catalog.Domain.Categories;

namespace OrderPro.Modules.Catalog.UnitTests.Categories;

public sealed class CategoryTests
{
    [Fact]
    public void Create_rejects_self_parent()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        Category category = Category.Create("Dairy", "dairy", null, now).Value;

        Assert.True(category.Configure(category.Id, new HashSet<Guid>(), null, 0, null, true).IsFailure);
    }

    [Fact]
    public void Update_rejects_parent_cycle()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        Category parent = Category.Create("Food", "food", null, now).Value;
        Category child = Category.Create("Dairy", "dairy", parent.Id, now).Value;

        Assert.True(child.Update("Dairy", "dairy", parent.Id, new HashSet<Guid> { parent.Id }, null, 0, null, true).IsFailure);
        Assert.True(child.Update("Milk", "milk", parent.Id, new HashSet<Guid>(), null, 1, null, true).IsSuccess);
        Assert.Equal("Milk", child.Name);
        Assert.Equal("milk", child.Slug);
    }
}
