using OrderPro.Modules.Catalog.Domain.Products;

namespace OrderPro.Modules.Catalog.Infrastructure.Products;

internal static class ProductUnitStorage
{
    public static ProductUnit Parse(string? value) =>
        ProductUnitParser.TryParse(value, out ProductUnit unit) ? unit : ProductUnit.Unknown;
}
