using OrderPro.Modules.Catalog.Domain.Brands;
using OrderPro.Modules.Catalog.Domain.Categories;
using OrderPro.Modules.Catalog.Domain.Categories.CategoryMethodRestrictions;
using OrderPro.Modules.Catalog.Domain.HomepageSections;
using OrderPro.Modules.Catalog.Domain.HomepageSections.HomepageAudienceRestrictions;
using OrderPro.Modules.Catalog.Domain.HomepageSections.HomepageSectionProducts;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Domain.Products.ProductAudienceRestrictions;
using OrderPro.Modules.Catalog.Domain.Products.ProductCategoryMemberships;
using OrderPro.Modules.Catalog.Domain.Products.ProductImages;
using OrderPro.Modules.Catalog.Domain.ProductStockAlerts;
using OrderPro.Modules.Catalog.Domain.TaxRates;
using OrderPro.Modules.Catalog.Domain.VendorProductReadModels;
using OrderPro.Modules.Catalog.Domain.WishlistItems;
using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

namespace OrderPro.Modules.Catalog.Infrastructure.Database;

public sealed class CatalogDbContext(DbContextOptions<CatalogDbContext> options) : ModuleDbContext(options)
{
    internal DbSet<Brand> Brands { get; set; }
    internal DbSet<TaxRate> TaxRates { get; set; }
    internal DbSet<Category> Categories { get; set; }
    internal DbSet<CategoryMethodRestriction> CategoryMethodRestrictions { get; set; }
    internal DbSet<Product> Products { get; set; }
    internal DbSet<ProductCategoryMembership> ProductCategories { get; set; }
    internal DbSet<ProductAudienceRestriction> ProductAudienceRestrictions { get; set; }
    internal DbSet<ProductImage> ProductImages { get; set; }
    internal DbSet<WishlistItem> WishlistItems { get; set; }
    internal DbSet<ProductStockAlert> ProductStockAlerts { get; set; }
    internal DbSet<HomepageSection> HomepageSections { get; set; }
    internal DbSet<HomepageSectionProduct> HomepageSectionProducts { get; set; }
    internal DbSet<HomepageAudienceRestriction> HomepageAudienceRestrictions { get; set; }
    internal DbSet<VendorProductReadModel> VendorProductReadModels { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schemas.Catalog);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CatalogDbContext).Assembly);

        modelBuilder.ConfigureModuleMessaging(Schemas.Catalog, useCoveringInboxClaimIndex: true);
    }
}
