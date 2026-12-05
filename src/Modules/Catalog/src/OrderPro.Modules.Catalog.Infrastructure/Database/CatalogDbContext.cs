using OrderPro.Modules.Catalog.Domain.Brands;
using OrderPro.Modules.Catalog.Domain.CatalogMutationReceipts;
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
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Inbox;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;

namespace OrderPro.Modules.Catalog.Infrastructure.Database;

public sealed class CatalogDbContext(DbContextOptions<CatalogDbContext> options) : DbContext(options), IUnitOfWork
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
    internal DbSet<CatalogMutationReceipt> MutationReceipts { get; set; }
    internal DbSet<VendorProductReadModel> VendorProductReadModels { get; set; }

    public async Task<Result> SaveAsync(
        Error concurrencyError,
        Error conflictError,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result.Failure(concurrencyError);
        }
        catch (DbUpdateException)
        {
            return Result.Failure(conflictError);
        }
    }

    public void ClearChanges() => ChangeTracker.Clear();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schemas.Catalog);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CatalogDbContext).Assembly);

        modelBuilder.ApplyConfiguration(new OutboxMessageConfiguration());
        modelBuilder.ApplyConfiguration(new OutboxMessageConsumerConfiguration());

        modelBuilder.ApplyConfiguration(new InboxMessageConfiguration());
        modelBuilder.ApplyConfiguration(new InboxMessageConsumerConfiguration());
    }
}
