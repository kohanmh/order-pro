using System.Reflection;
using System.Text.Json;
using FluentAssertions;
using OrderPro.Modules.Catalog.Application.Products.Queries.ExportAdminProducts;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetAdminProducts;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetAdminProductSelection;
using OrderPro.Modules.Catalog.Presentation.Products;

namespace OrderPro.Modules.Catalog.ContractTests;

public sealed class AdminProductListContractTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    [Theory]
    [InlineData(typeof(GetAdminProductsQuery))]
    [InlineData(typeof(ExportAdminProductsQuery))]
    [InlineData(typeof(GetAdminProductSelectionQuery))]
    [InlineData(typeof(AdminProductListBody))]
    public void List_export_and_selection_accept_the_same_filters(Type contract)
    {
        contract.GetProperties(BindingFlags.Public | BindingFlags.Instance).Select(property => property.Name)
            .Should().Contain(["Sku", "Barcode", "VendorId", "CategoryId", "CategoryIds", "BrandId", "TaxRateId", "IsActive", "HasImage", "Unit"]);
    }

    [Fact]
    public void Query_body_binds_the_new_filters_in_camel_case()
    {
        var vendorId = Guid.NewGuid();
        AdminProductListBody body = JsonSerializer.Deserialize<AdminProductListBody>(
            $$"""{"sku":"A-1","barcode":"0626","vendorId":"{{vendorId}}"}""", Web)!;

        body.Sku.Should().Be("A-1");
        body.Barcode.Should().Be("0626");
        body.VendorId.Should().Be(vendorId);
    }

    [Fact]
    public void Row_carries_its_vendors_as_id_and_name()
    {
        var vendorId = Guid.NewGuid();
        var row = new ProductAdminResponse(
            Guid.NewGuid(), "Milk", "A-1", "0626", "عدد", 1, 100, true, false, "AQ==", null, null, null,
            [new ProductAdminVendorResponse(vendorId, "Alborz")]);

        using var json = JsonDocument.Parse(JsonSerializer.Serialize(row, Web));

        JsonElement vendor = json.RootElement.GetProperty("vendors")[0];
        vendor.GetProperty("id").GetGuid().Should().Be(vendorId);
        vendor.GetProperty("name").GetString().Should().Be("Alborz");
    }
}