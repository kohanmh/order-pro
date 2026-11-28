using OrderPro.Modules.Catalog.Domain.Categories;
using OrderPro.Modules.Catalog.Domain.Products;
namespace OrderPro.Modules.Catalog.Domain.TaxRates;

public enum TaxRateSource
{
    Product = 0,
    Category = 1,
    Default = 2
}
