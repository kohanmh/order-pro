
using OrderPro.Modules.Catalog.Domain.Products;
namespace OrderPro.Modules.Catalog.UnitTests.Products;

public sealed class ProductImportSheetTests
{
    private const string Header =
        "name,slug,sku,barcode,brand_name,description,unit,min_order_quantity,max_order_quantity,pack_size,pieces_per_carton,price,is_active,is_featured,sort_order";

    [Fact]
    public void Read_reports_missing_column_duplicate_sku_and_negative_price_together()
    {
        string csv =
            """
            name,slug,sku,barcode,brand_name,description,unit,min_order_quantity,max_order_quantity,pack_size,pieces_per_carton,price,is_active,is_featured
            Milk,milk,SKU-1,,Acme,,piece,1,0,1,0,-2,0,0
            Yogurt,yogurt,sku-1,,Acme,,piece,1,0,1,0,10,0,0
            """;

        ProductImportRead read = ProductImportSheet.Read(csv);

        Assert.Contains("missing_column|sort_order", read.Issues);
        Assert.Contains("negative_price|2|price", read.Issues);
        Assert.Contains("duplicate_sku|3|sku", read.Issues);
        Assert.Empty(read.Rows);
    }

    [Fact]
    public void Read_accepts_a_complete_inactive_row()
    {
        string csv = Header + "\nMilk,milk,SKU-1,,Acme,,kg,1,0,1,0,12.5,0,1,3\n";

        ProductImportRead read = ProductImportSheet.Read(csv);

        Assert.Empty(read.Issues);
        ProductImportRow row = Assert.Single(read.Rows);
        Assert.Equal(ProductUnit.Kg, row.Unit);
        Assert.Equal(12.5m, row.Price);
        Assert.Equal("0", row.IsActiveRaw);
        Assert.True(row.IsFeatured);
        Assert.Equal(3, row.SortOrder);
    }
}
