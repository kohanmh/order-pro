using OrderPro.Modules.Catalog.Bootstrapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Domain.Brands;
using OrderPro.Modules.Catalog.Domain.Categories;
using OrderPro.Modules.Catalog.Domain.HomepageSections;
using OrderPro.Modules.Catalog.Domain.ProductStockAlerts;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Domain.Products.ProductImages;
using OrderPro.Modules.Catalog.Domain.TaxRates;
using OrderPro.Modules.Catalog.Domain.WishlistItems;
using OrderPro.Modules.Catalog.Infrastructure;
using OrderPro.Modules.Catalog.Infrastructure.Database;
using OrderPro.Modules.Catalog.Infrastructure.Database.Commands;

namespace OrderPro.Modules.Catalog.IntegrationTests;

public sealed class CatalogCommandRepositoryTests
{
    [Theory]
    [InlineData(typeof(IBrandRepository), typeof(Brand))]
    [InlineData(typeof(ICategoryRepository), typeof(Category))]
    [InlineData(typeof(IHomepageSectionRepository), typeof(HomepageSection))]
    [InlineData(typeof(IProductRepository), typeof(Product))]
    [InlineData(typeof(IProductImageRepository), typeof(ProductImage))]
    [InlineData(typeof(IProductStockAlertRepository), typeof(ProductStockAlert))]
    [InlineData(typeof(ITaxRateRepository), typeof(TaxRate))]
    [InlineData(typeof(IWishlistItemRepository), typeof(WishlistItem))]
    public void Production_registration_resolves_scoped_generic_repository(Type contract, Type entity)
    {
        using ServiceProvider provider = CreateProvider();
        using IServiceScope scope = provider.CreateScope();
        object repository = scope.ServiceProvider.GetRequiredService(contract);

        Type genericBase = typeof(GenericCommandRepository<,,>)
            .MakeGenericType(entity, typeof(Guid), typeof(CatalogDbContext));

        Assert.True(genericBase.IsInstanceOfType(repository));
        Assert.Same(repository, scope.ServiceProvider.GetRequiredService(contract));
    }

    [Fact]
    public async Task Repository_stages_changes_in_the_unit_of_work_context()
    {
        using ServiceProvider provider = CreateProvider();
        using IServiceScope scope = provider.CreateScope();
        IServiceProvider services = scope.ServiceProvider;
        CatalogDbContext context = services.GetRequiredService<CatalogDbContext>();
        IBrandRepository repository = services.GetRequiredService<IBrandRepository>();
        CatalogUnitOfWork unitOfWork = Assert.IsType<CatalogUnitOfWork>(services.GetRequiredService<IUnitOfWork>());
        var brand = Brand.Create("Brand", "brand", DateTime.UnixEpoch);

        repository.Insert(brand);

        Assert.Equal(EntityState.Added, context.Entry(brand).State);
        Assert.Same(brand, await repository.GetAsync(brand.Id, TestContext.Current.CancellationToken));

        unitOfWork.ClearChanges();

        Assert.Equal(EntityState.Detached, context.Entry(brand).State);
    }

    [Fact]
    public void Deleting_a_homepage_section_stages_removal_of_both_child_collections()
    {
        using ServiceProvider provider = CreateProvider();
        using IServiceScope scope = provider.CreateScope();
        CatalogDbContext context = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        IHomepageSectionRepository repository = scope.ServiceProvider.GetRequiredService<IHomepageSectionRepository>();
        HomepageSection section = HomepageSection.Create("Featured", HomepageDisplayType.Standard, 1, DateTime.UnixEpoch).Value;
        section.ReplaceProducts([(Guid.NewGuid(), 1)]);
        section.ReplaceAudienceRestrictions([(HomepageAudienceKind.Customer, Guid.NewGuid())]);
        context.Attach(section);

        repository.Delete(section);

        Assert.Equal(EntityState.Deleted, context.Entry(section).State);
        Assert.Equal(EntityState.Deleted, context.Entry(Assert.Single(section.Products)).State);
        Assert.Equal(EntityState.Deleted, context.Entry(Assert.Single(section.AudienceRestrictions)).State);
    }

    private static ServiceProvider CreateProvider()
    {
        using var configuration = new ConfigurationManager
        {
            ["ConnectionStrings:WriteDatabase"] = "Server=localhost;Database=ModelOnly;Integrated Security=True;TrustServerCertificate=True",
            ["ConnectionStrings:ReadDatabase"] = "Server=unused;Database=ModelOnly;User ID=fixture_read;Password=unused"
        };

        return new ServiceCollection().AddLogging().AddCatalogModule(configuration).BuildServiceProvider();
    }
}
