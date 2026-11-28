using System.Reflection;
using OrderPro.Modules.Catalog.Application.Homepage.Queries.GetHomepage;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProduct;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProductsByIds;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProductSubstitutes;
using OrderPro.Modules.Catalog.Application.Products.Queries.SearchProductByBarcode;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Catalog.Application.Wishlist.Queries.GetWishlist;

namespace OrderPro.Modules.Catalog.UnitTests.Products;

public sealed class StorefrontPricingRouteParityTests
{
    [Fact]
    public void All_storefront_routes_use_the_shared_pricing_reference()
    {
        Type[] handlers =
        [
            typeof(GetHomepageQueryHandler),
            typeof(GetProductsQueryHandler),
            typeof(GetProductQueryHandler),
            typeof(GetProductsByIdsQueryHandler),
            typeof(SearchProductByBarcodeQueryHandler),
            typeof(GetWishlistQueryHandler),
            typeof(GetProductSubstitutesQueryHandler)
        ];

        foreach (Type handler in handlers)
        {
            ConstructorInfo constructor = Assert.Single(handler.GetConstructors(
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic));

            Assert.Contains(
                constructor.GetParameters(),
                parameter => parameter.ParameterType == typeof(IStorefrontProductPricing));
        }
    }
}
