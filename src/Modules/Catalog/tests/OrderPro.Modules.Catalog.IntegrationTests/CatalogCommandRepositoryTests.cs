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
    [InlineData(typeof(IBrandCommandRepository), typeof(Brand))]
    [InlineData(typeof(ICategoryCommandRepository), typeof(Category))]
    [InlineData(typeof(IHomepageSectionCommandRepository), typeof(HomepageSection))]
    [InlineData(typeof(IProductCommandRepository), typeof(Product))]
    [InlineData(typeof(IProductImageCommandRepository), typeof(ProductImage))]
    [InlineData(typeof(IProductStockAlertCommandRepository), typeof(ProductStockAlert))]
    [InlineData(typeof(ITaxRateCommandRepository), typeof(TaxRate))]
    [InlineData(typeof(IWishlistItemCommandRepository), typeof(WishlistItem))]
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
        IBrandCommandRepository repository = services.GetRequiredService<IBrandCommandRepository>();
        CatalogUnitOfWork unitOfWork = Assert.IsType<CatalogUnitOfWork>(services.GetRequiredService<IUnitOfWork>());
        var brand = Brand.Create("Brand", "brand", DateTime.UnixEpoch);

        repository.Add(brand);

        Assert.Equal(EntityState.Added, context.Entry(brand).State);
        Assert.Same(brand, await repository.GetByIdAsync(brand.Id, TestContext.Current.CancellationToken));

        unitOfWork.ClearChanges();

        Assert.Equal(EntityState.Detached, context.Entry(brand).State);
    }

    [Fact]
    public void Deleting_a_homepage_section_stages_removal_of_both_child_collections()
    {
        using ServiceProvider provider = CreateProvider();
        using IServiceScope scope = provider.CreateScope();
        CatalogDbContext context = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        IHomepageSectionCommandRepository repository = scope.ServiceProvider.GetRequiredService<IHomepageSectionCommandRepository>();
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
