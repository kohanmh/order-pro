namespace OrderPro.Modules.Catalog.Presentation;

internal static class Permissions
{
    internal const string ReadBrands = "brands-read";
    internal const string GetBrands = ReadBrands;
    internal const string CreateBrands = "brands-create";
    internal const string UpdateBrands = "brands-update";
    internal const string DeleteBrands = "brands-delete";

    internal const string ReadCategories = "categories-read";
    internal const string CreateCategories = "categories-create";
    internal const string UpdateCategories = "categories-update";
    internal const string DeleteCategories = "categories-delete";

    internal const string ReadTaxRates = "tax-rates-read";
    internal const string CreateTaxRates = "tax-rates-create";
    internal const string UpdateTaxRates = "tax-rates-update";
    internal const string DeleteTaxRates = "tax-rates-delete";

    internal const string ReadHomepageSections = "homepage-sections-read";
    internal const string CreateHomepageSections = "homepage-sections-create";
    internal const string UpdateHomepageSections = "homepage-sections-update";
    internal const string DeleteHomepageSections = "homepage-sections-delete";

    internal const string ReadProductImages = "product-images-read";
    internal const string CreateProductImages = "product-images-create";
    internal const string UpdateProductImages = "product-images-update";
    internal const string DeleteProductImages = "product-images-delete";

    internal const string ReadWishlist = "wishlist-read";
    internal const string DeleteWishlist = "wishlist-delete";

    internal const string UploadCatalogMedia = "catalog-media-upload";
    internal const string MaintainCatalog = "catalog-maintenance";

    internal const string ReadProducts = "products-read";
    internal const string CreateProducts = "products-create";
    internal const string UpdateProducts = "products-update";
    internal const string DeleteProducts = "products-delete";
    internal const string ImportProducts = "products-import";
    internal const string ExportProducts = "products-export";

    /// <summary>Customer app: product list/search/homepage/brands/categories.</summary>
    internal const string CustomerCatalogRead = OrderPro.Modules.Catalog.PublicApi.CatalogStorefrontPermissions.Read;
    /// <summary>Customer app: wishlist get/toggle.</summary>
    internal const string CustomerWishlistWrite = "customer-wishlist:write";
}
