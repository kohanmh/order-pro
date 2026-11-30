using System.Data;
using Dapper;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProductLookups;

namespace OrderPro.Modules.Catalog.UnitTests.Products;

public sealed class ProductLookupMaterializationTests
{
    [Fact]
    public void Dapper_materializes_vendor_and_tax_when_vendor_column_precedes_tax()
    {
        var productId = Guid.NewGuid();
        var vendorId = Guid.NewGuid();
        using var table = new DataTable();
        table.Columns.Add("Id", typeof(Guid));
        table.Columns.Add("Name", typeof(string));
        table.Columns.Add("Sku", typeof(string));
        table.Columns.Add("MinOrderQuantity", typeof(int));
        table.Columns.Add("MaxOrderQuantity", typeof(int));
        table.Columns.Add("PackSize", typeof(int));
        table.Columns.Add("BasePrice", typeof(decimal));
        table.Columns.Add("VendorId", typeof(Guid));
        table.Columns.Add("TaxPercent", typeof(decimal));
        table.Rows.Add(productId, "Product", "SKU", 1, 100, 12, 1000m, vendorId, 9m);

        using DataTableReader reader = table.CreateDataReader();
        Assert.True(reader.Read());
        ProductLookupItemResponse item = reader.GetRowParser<ProductLookupItemResponse>()(reader);

        Assert.Equal(productId, item.Id);
        Assert.Equal(vendorId, item.VendorId);
        Assert.Equal(9m, item.TaxPercent);
        Assert.Equal(1000m, item.BasePrice);
    }
}
