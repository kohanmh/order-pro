using System.Data;
using Dapper;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

namespace OrderPro.Modules.Catalog.UnitTests.Products;

public sealed class CategoryTreeMaterializationTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Dapper_materializes_category_tree_with_or_without_is_active(bool includeIsActive)
    {
        var id = Guid.NewGuid();
        var parentId = Guid.NewGuid();
        using var table = new DataTable();
        table.Columns.Add("Id", typeof(Guid));
        table.Columns.Add("ParentId", typeof(Guid));
        table.Columns.Add("Slug", typeof(string));
        if (includeIsActive)
        {
            table.Columns.Add("IsActive", typeof(bool));
            table.Rows.Add(id, parentId, "child", false);
        }
        else
        {
            table.Rows.Add(id, parentId, "child");
        }

        using DataTableReader reader = table.CreateDataReader();
        Assert.True(reader.Read());
        CategoryTreeRow row = reader.GetRowParser<CategoryTreeRow>()(reader);

        Assert.Equal(id, row.Id);
        Assert.Equal(parentId, row.ParentId);
        Assert.Equal("child", row.Slug);
        Assert.Equal(!includeIsActive, row.IsActive);
    }
}
