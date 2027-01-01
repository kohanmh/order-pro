using System.Reflection;
using MediatR;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Domain.Categories;
using OrderPro.Modules.Catalog.Domain.Brands;
using OrderPro.Modules.Catalog.Application.Products.Commands.CreateProduct;
using OrderPro.Modules.Catalog.Application.ProductStockAlerts.Commands.CreateProductStockAlert;
using OrderPro.Modules.Catalog.Bootstrapper;
using OrderPro.Modules.Catalog.Domain;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Domain.Products.ProductImages;
using OrderPro.Modules.Catalog.Domain.ProductStockAlerts;
using OrderPro.Modules.Catalog.Infrastructure.Database;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Inventory.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Catalog.IntegrationTests;

public sealed partial class CatalogProductFlowsSqlTests
{
    [Fact]
    public async Task CreateProduct_commits_product_image_and_receipt_once_and_retries_after_rollback()
    {
        await using Scenario catalog = await Scenario.CreateAsync();
        CreateProductCommand command = catalog.ProductCommand("product") with { Images = [new("temp/sample.jpg", IsPrimary: true)] };

        catalog.FailAfterProductWrite = true;
        Assert.Equal(ProductErrors.SlugAlreadyExists, (await catalog.SendAsync(command)).Error);
        await catalog.ReadAsync(async db =>
        {
            Assert.Empty(await db.Set<Product>().ToListAsync(catalog.Token));
            Assert.Empty(await db.Set<ProductImage>().ToListAsync(catalog.Token));
            Assert.Empty(await db.Set<IdempotencyRecord>().ToListAsync(catalog.Token));
        });
        Assert.Equal(0, catalog.ImageMoves);

        Guid id = (await catalog.SendAsync(command)).Value;
        Assert.Equal(id, (await catalog.SendAsync(command)).Value);
        Assert.Equal(CatalogErrors.IdempotencyConflict, (await catalog.SendAsync(command with { Price = 16 })).Error);
        Assert.Equal(ProductErrors.SlugAlreadyExists, (await catalog.SendAsync(command with { IdempotencyKey = "other" })).Error);
        Assert.Equal(ProductErrors.SkuAlreadyExists, (await catalog.SendAsync(command with
        {
            Slug = "other",
            IdempotencyKey = "other"
        })).Error);
        Assert.Equal(1, catalog.ImageMoves);
        Assert.True(catalog.ProductWasCommittedWhenImageMoved);

        await catalog.ReadAsync(async db =>
        {
            Product product = Assert.Single(await db.Set<Product>().Include(item => item.Images).Include(item => item.CategoryMemberships).ToListAsync(catalog.Token));
            Assert.Equal(id, product.Id);
            Assert.Equal(catalog.VendorId, product.VendorID);
            Assert.Single(product.CategoryMemberships);
            Assert.Equal("product/sample.jpg", Assert.Single(product.Images).ImagePath);
            IdempotencyRecord receipt = Assert.Single(await db.Set<IdempotencyRecord>().ToListAsync(catalog.Token));
            Assert.Equal(id, receipt.ResourceId);
        });
    }

    [Fact]
    public async Task CreateProduct_rejects_bad_vendor_unit_and_missing_image_without_writing()
    {
        await using Scenario catalog = await Scenario.CreateAsync();
        CreateProductCommand command = catalog.ProductCommand("reject");
        Assert.Equal(ProductErrors.VendorRequired, (await catalog.SendAsync(command with { VendorId = null })).Error);
        catalog.VendorAvailable = false;
        Assert.Equal(ProductErrors.VendorUnavailable, (await catalog.SendAsync(command)).Error);
        catalog.VendorAvailable = true;
        Assert.Equal(ProductErrors.InvalidUnit, (await catalog.SendAsync(command with { Unit = "unsupported" })).Error);
        catalog.ImageExists = false;
        Assert.Equal(ProductImageErrors.ImageNotFound,
            (await catalog.SendAsync(command with { Images = [new("temp/missing.jpg")] })).Error);
        using var canceled = new CancellationTokenSource();
        await canceled.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => catalog.SendAsync(command, canceled.Token));

        await catalog.ReadAsync(async db =>
        {
            Assert.Empty(await db.Set<Product>().ToListAsync(catalog.Token));
            Assert.Empty(await db.Set<IdempotencyRecord>().ToListAsync(catalog.Token));
        });
        Assert.Equal(0, catalog.ImageMoves);
    }

    [Fact]
    public async Task Stock_alert_enforces_scope_stock_and_uniqueness_and_persists_only_one_pending_alert()
    {
        await using Scenario catalog = await Scenario.CreateAsync();
        catalog.OfferProductId = (await catalog.SendAsync(catalog.ProductCommand("offer"))).Value;
        var command = new CreateProductStockAlertCommand(catalog.UserId, catalog.CustomerId, catalog.StoreId, catalog.OfferId);

        catalog.AudienceStatus = CustomerStorefrontAudienceStatus.StoreNotAllowed;
        Assert.Equal(ProductStockAlertErrors.StoreUnavailable, (await catalog.SendAsync(command)).Error);
        catalog.AudienceStatus = CustomerStorefrontAudienceStatus.Accessible;
        catalog.Grant = new ProductCategoryGrant(true, []);
        Assert.Equal(ProductStockAlertErrors.OfferUnavailable, (await catalog.SendAsync(command)).Error);
        catalog.Grant = new ProductCategoryGrant(false, []);
        var inventoryFailure = Error.Problem("Inventory.TestUnavailable", "Inventory failed.");
        catalog.Stock = Result.Failure<decimal>(inventoryFailure);
        Assert.Equal(inventoryFailure, (await catalog.SendAsync(command)).Error);
        catalog.Stock = 2m;
        Assert.Equal(ProductStockAlertErrors.AlreadyAvailable, (await catalog.SendAsync(command)).Error);

        catalog.Stock = 1m;
        catalog.FailBeforeAlertWrite = true;
        Assert.Equal(ProductStockAlertErrors.SaveConflict, (await catalog.SendAsync(command)).Error);
        await catalog.ReadAsync(async db =>
            Assert.Empty(await db.Set<ProductStockAlert>().ToListAsync(catalog.Token)));

        Guid id = (await catalog.SendAsync(command)).Value;
        Assert.Equal(ProductStockAlertErrors.AlreadyRequested, (await catalog.SendAsync(command)).Error);
        await catalog.ReadAsync(async db =>
        {
            ProductStockAlert alert = Assert.Single(await db.Set<ProductStockAlert>().ToListAsync(catalog.Token));
            Assert.Equal(id, alert.Id);
            Assert.Equal((catalog.UserId, catalog.CustomerId, catalog.StoreId, catalog.OfferId),
                (alert.UserId, alert.CustomerId, alert.StoreId, alert.VendorProductId));
            Assert.Equal(ProductStockAlertStatus.Pending, alert.Status);
            Assert.Empty(await db.Set<OutboxMessage>().ToListAsync(catalog.Token));
        });
    }

    [Fact]
    public async Task Concurrent_stock_alerts_commit_one_pending_row_and_map_the_losing_write_to_duplicate()
    {
        await using Scenario catalog = await Scenario.CreateAsync();
        catalog.OfferProductId = (await catalog.SendAsync(catalog.ProductCommand("race"))).Value;
        catalog.SynchronizeAlertWrites = true;
        var command = new CreateProductStockAlertCommand(catalog.UserId, catalog.CustomerId, catalog.StoreId, catalog.OfferId);

        Result<Guid>[] outcomes = await Task.WhenAll(catalog.SendAsync(command), catalog.SendAsync(command));

        Guid winner = Assert.Single(outcomes, outcome => outcome.IsSuccess).Value;
        Assert.Equal(ProductStockAlertErrors.AlreadyRequested, Assert.Single(outcomes, outcome => outcome.IsFailure).Error);
        await catalog.ReadAsync(async db =>
        {
            ProductStockAlert alert = Assert.Single(await db.Set<ProductStockAlert>().ToListAsync(catalog.Token));
            Assert.Equal(winner, alert.Id);
        });
    }

    [Fact]
    public async Task CatalogApi_delegates_to_real_queries_and_preserves_mapping_scope_failures_and_cancellation()
    {
        await using Scenario catalog = await Scenario.CreateAsync();
        Guid id = (await catalog.SendAsync(catalog.ProductCommand("lookup"))).Value;
        var missing = Guid.NewGuid();
        await using AsyncServiceScope scope = catalog.Services.CreateAsyncScope();
        ICatalogQueryApi api = scope.ServiceProvider.GetRequiredService<ICatalogQueryApi>();

        Assert.Empty(await api.LookupProductsAsync([], catalog.Token));
        CatalogProductLookupItem item = Assert.Single(await api.LookupProductsAsync([id, missing, id], catalog.Token));
        Assert.Equal(id, item.Id);
        Assert.Equal(catalog.VendorId, item.VendorId);
        Assert.Equal("sku-lookup", item.Sku);
        Assert.Equal(id, Assert.Single(await api.LookupProductDisplaysAsync([id], catalog.Token)).Id);
        ICatalogLookupApi lookup = scope.ServiceProvider.GetRequiredService<ICatalogLookupApi>();
        Assert.Same(api, lookup);
        CatalogLookupProduct detail = Assert.Single((await lookup.LookupProductDetailsAsync([id, missing, id], catalog.Token)).Value);
        Assert.Equal(id, detail.Id);
        Assert.Equal("sku-lookup", detail.Sku);
        CatalogLookupCategory absent = Assert.Single((await lookup.LookupCategoriesAsync([missing, missing], catalog.Token)).Value);
        Assert.Equal(missing, absent.Id);
        Assert.Empty(absent.Name);
        Assert.Null(absent.Parent);
        ICatalogIntelligenceApi intelligence = scope.ServiceProvider.GetRequiredService<ICatalogIntelligenceApi>();
        Assert.Same(api, intelligence);
        Assert.Equal(id, (await intelligence.GetProductAsync(id, catalog.Token)).Value.Id);
        Assert.Equal(ErrorType.NotFound, (await intelligence.GetProductAsync(missing, catalog.Token)).Error.Type);
        catalog.VendorProfiles = Result.Failure<IReadOnlyList<PricingVendorProfile>>(Error.Problem("Pricing.Unavailable", "Unavailable."));
        Assert.Empty(await api.LookupProductDisplaysAsync([id], catalog.Token));
        Assert.True((await lookup.LookupProductDetailsAsync([id], catalog.Token)).IsFailure);
        Assert.Contains(id, await api.SearchProductIdsAsync("Product lookup", catalog.Token));

        CatalogProductDiscountFacts facts = (await api.GetProductDiscountFactsAsync(id, catalog.CustomerId,
            catalog.StoreId, catalog.UserId, catalog.Token)).Value;
        Assert.Equal(id, facts.ProductId);
        Assert.Equal(catalog.VendorId, facts.VendorId);
        Assert.Equal(facts.ProductSku, Assert.Single((await api.GetProductDiscountFactsManyAsync([id, id],
            catalog.CustomerId, catalog.StoreId, catalog.UserId, catalog.Token)).Value).ProductSku);
        Assert.Equal(ProductErrors.NotFound(missing), (await api.GetProductDiscountFactsManyAsync([id, missing],
            catalog.CustomerId, catalog.StoreId, catalog.UserId, catalog.Token)).Error);
        Assert.Equal(new[] { id }, (await api.GetPermittedProductIdsAsync([missing, id, id], catalog.UserId, catalog.Token)).Value);

        catalog.Grant = new ProductCategoryGrant(true, []);
        Assert.Empty((await api.GetPermittedProductIdsAsync([id], catalog.UserId, catalog.Token)).Value);
        Assert.Equal(ProductErrors.CategoryNotPermitted, (await api.GetProductDiscountFactsAsync(id,
            catalog.CustomerId, catalog.StoreId, catalog.UserId, catalog.Token)).Error);
        catalog.Grant = new ProductCategoryGrant(false, []);
        Assert.Contains(id, (await api.GetPromotionScopedProductIdsAsync([id], catalog.CustomerId, catalog.StoreId,
            catalog.UserId, catalog.Token)).Value);
        catalog.AudienceStatus = CustomerStorefrontAudienceStatus.Unavailable;
        Assert.True((await api.GetPromotionScopedProductIdsAsync([id], catalog.CustomerId, catalog.StoreId,
            catalog.UserId, catalog.Token)).IsFailure);

        using var canceled = new CancellationTokenSource();
        await canceled.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => api.LookupProductsAsync([id], canceled.Token));
    }

    [Fact]
    public async Task CatalogApi_imports_brand_and_maps_item_level_results_through_real_command_handler()
    {
        await using Scenario catalog = await Scenario.CreateAsync();
        await using AsyncServiceScope scope = catalog.Services.CreateAsyncScope();
        ICatalogImportApi api = scope.ServiceProvider.GetRequiredService<ICatalogImportApi>();
        Assert.Empty((await api.ImportBrandsAsync(new([]), catalog.Token)).Results);

        var id = Guid.NewGuid();
        var item = new ImportCatalogBrandItem(id, CatalogBrandImportActions.Upsert, "brand", "Imported brand", "imported");
        ImportCatalogBrandItemResult success = Assert.Single((await api.ImportBrandsAsync(new([item]), catalog.Token)).Results);
        Assert.Equal(id, success.Id);
        Assert.True(success.Succeeded);
        Assert.Null(success.ErrorCode);

        catalog.FailBeforeBrandWrite = true;
        var rejectedId = Guid.NewGuid();
        ImportCatalogBrandItemResult failed = Assert.Single((await api.ImportBrandsAsync(
            new([item with { Id = rejectedId, Slug = "rejected", IdempotencyKey = "rejected" }]), catalog.Token)).Results);
        Assert.Equal(rejectedId, failed.Id);
        Assert.False(failed.Succeeded);
        Assert.Equal(BrandErrors.SlugAlreadyExists.Code, failed.ErrorCode);

        await catalog.ReadAsync(async db =>
            Assert.Equal("imported", Assert.Single(await db.Set<Brand>().ToListAsync(catalog.Token)).Slug));
    }

    private sealed class Scenario : IAsyncDisposable
    {
        public CancellationToken Token { get; } = TestContext.Current.CancellationToken;
        private Guid CategoryId { get; } = Guid.NewGuid();
        public Guid VendorId { get; } = Guid.NewGuid();
        public Guid UserId { get; } = Guid.NewGuid();
        public Guid CustomerId { get; } = Guid.NewGuid();
        public Guid StoreId { get; } = Guid.NewGuid();
        public Guid OfferId { get; } = Guid.NewGuid();
        private Guid BranchId { get; } = Guid.NewGuid();
        public Guid OfferProductId { get; set; }
        public bool VendorAvailable { get; set; } = true;
        public Result<IReadOnlyList<PricingVendorProfile>> VendorProfiles { get; set; } = Result.Success<IReadOnlyList<PricingVendorProfile>>([]);
        public bool ImageExists { get; set; } = true;
        public bool FailAfterProductWrite { get; set; }
        public bool FailBeforeAlertWrite { get; set; }
        public bool FailBeforeBrandWrite { get; set; }
        public bool SynchronizeAlertWrites { get; set; }
        public int ImageMoves { get; private set; }
        public bool ProductWasCommittedWhenImageMoved { get; private set; }
        public Result<decimal> Stock { get; set; } = 0m;
        public Result<ProductCategoryGrant> Grant { get; set; } = new ProductCategoryGrant(false, []);
        public CustomerStorefrontAudienceStatus AudienceStatus { get; set; } = CustomerStorefrontAudienceStatus.Accessible;
        public ServiceProvider Services { get; }
        public IServiceCollection Registrations { get; }
        private CustomerStorefrontAudience? AccessibleAudience => AudienceStatus == CustomerStorefrontAudienceStatus.Accessible
            ? new(CustomerId, StoreId, [], [])
            : null;

        private Scenario(string connection)
        {
            using var configuration = new ConfigurationManager
            {
                ["ConnectionStrings:WriteDatabase"] = connection,
                ["ConnectionStrings:ReadDatabase"] = CatalogQueryTestServices.ReadPlaceholder(connection)
            };
            var saveProbe = new SaveProbe(this);
            Registrations = new ServiceCollection()
                .AddLogging()
                .AddSingleton<IDateTimeProvider, TestClock>()
                .AddApplication([CatalogModule.ApplicationAssembly])
                .AddCatalogModule(configuration)
                .AddKeyedSingleton<IDbConnectionFactory>(typeof(OrderPro.Modules.Catalog.Infrastructure.CatalogQueryModule), new DbConnectionFactory(connection))
                .ConfigureDbContext<CatalogDbContext>(options => options.AddInterceptors(saveProbe))
                .AddSingleton(Stub<IPricingQueryApi>((method, args) => method.Name switch
                {
                    nameof(IPricingQueryApi.GetActiveVendorIdsAsync) => Task.FromResult<IReadOnlyList<Guid>>(VendorAvailable ? [VendorId] : []),
                    nameof(IPricingQueryApi.GetActiveVendorOwnersAsync) => Task.FromResult<IReadOnlyList<PricingProductVendorOwner>>(
                        ((IReadOnlyCollection<Guid>)args[0]!).Select(id => new PricingProductVendorOwner(id, VendorId)).ToArray()),
                    nameof(IPricingQueryApi.LookupVendorProfilesAsync) => Task.FromResult(VendorProfiles),
                    nameof(IPricingQueryApi.ResolveActiveSupplyPairsAsync) => Task.FromResult(Result.Success<IReadOnlyList<PricingSupplyOffer>>(
                        VendorAvailable && OfferProductId != Guid.Empty && ((IReadOnlyCollection<PricingSupplyPair>)args[0]!).Any(pair => pair.ProductId == OfferProductId && pair.VendorBranchId == BranchId && pair.VendorId == VendorId)
                            ? [new(OfferProductId, VendorId, BranchId, OfferId, 2, "active")] : [])),
                    nameof(IPricingQueryApi.GetActiveBranchProductsAsync) => Task.FromResult<IReadOnlyList<PricingActiveBranchProduct>>(OfferProductId == Guid.Empty
                        ? [] : [new(VendorId, BranchId, OfferProductId, OfferId, 2)]),
                    nameof(IPricingQueryApi.GetSelectedVendorListPricesAsync) or nameof(IPricingQueryApi.GetVendorListPricesAsync) =>
                        Task.FromResult<IReadOnlyList<PricingVendorListPrice>>([]),
                    nameof(IPricingQueryApi.GetActiveBranchProductAsync) =>
                        Task.FromResult<PricingActiveBranchProduct?>(new(VendorId, BranchId, OfferProductId, OfferId, 2)),
                    _ => throw new NotSupportedException(method.Name)
                }))
                .AddSingleton(Stub<ICustomerStoreAccessApi>((method, _) => method.Name == nameof(ICustomerStoreAccessApi.GetStorefrontAudienceAsync)
                    ? Task.FromResult(new CustomerStorefrontAudienceLookup(AudienceStatus,
                        AccessibleAudience))
                    : throw new NotSupportedException(method.Name)))
                .AddSingleton(Stub<ICustomerDirectoryApi>((method, _) => method.Name switch
                {
                    nameof(ICustomerDirectoryApi.GetAssignedVendorIdsForStoreAsync) => Task.FromResult<IReadOnlyList<Guid>>([VendorId]),
                    nameof(ICustomerDirectoryApi.GetStoreVendorBranchesAsync) => Task.FromResult(Result.Success<IReadOnlyList<CustomerStoreVendorBranch>>([new(BranchId, VendorId)])),
                    nameof(ICustomerDirectoryApi.GetStoreVendorBranchIdsAsync) => Task.FromResult<IReadOnlyList<Guid>>([BranchId]),
                    nameof(ICustomerDirectoryApi.GetCustomerNamesAsync) or nameof(ICustomerDirectoryApi.GetCustomerCategoryNamesAsync)
                        or nameof(ICustomerDirectoryApi.GetStoreCategoryNamesAsync) =>
                        Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>()),
                    _ => throw new NotSupportedException(method.Name)
                }))
                .AddSingleton(Stub<IInventoryAvailabilityApi>((method, args) => method.Name switch
                {
                    nameof(IInventoryAvailabilityApi.GetAvailableQuantityAsync) => Task.FromResult(Stock),
                    nameof(IInventoryAvailabilityApi.GetPositiveStockMapResultAsync) =>
                        Task.FromResult(Stock.IsFailure
                            ? Result.Failure<IReadOnlyDictionary<InventoryAvailabilityKey, bool>>(Stock.Error)
                            : Result.Success<IReadOnlyDictionary<InventoryAvailabilityKey, bool>>(
                                ((IReadOnlyList<InventoryBranchProductScope>)args[1]!).SelectMany(scope => scope.ProductIds.Select(product =>
                                    new KeyValuePair<InventoryAvailabilityKey, bool>(new(product, scope.VendorBranchId),
                                        Stock.Value >= (scope.MinimumQuantities?.GetValueOrDefault(product) ?? 1))))
                                    .ToDictionary(pair => pair.Key, pair => pair.Value))),
                    nameof(IInventoryAvailabilityApi.GetPositiveStockMapAsync) =>
                        Task.FromResult<IReadOnlyDictionary<Guid, bool>>(new Dictionary<Guid, bool>()),
                    _ => throw new NotSupportedException(method.Name)
                }))
                .AddSingleton(Stub<IUserProductAccess>((method, _) => method.Name == nameof(IUserProductAccess.GetAsync)
                    ? Task.FromResult(Grant)
                    : throw new NotSupportedException(method.Name)))
                .AddSingleton(Stub<IStorageProvider>((method, args) => method.Name switch
                {
                    nameof(IStorageProvider.ResolveFolder) => args[0],
                    nameof(IStorageProvider.ToPublicPath) => args[0] ?? string.Empty,
                    nameof(IStorageProvider.ExistsAsync) => Task.FromResult(ImageExists),
                    nameof(IStorageProvider.MoveAsync) => MoveImageAsync((string)args[0]!),
                    _ => throw new NotSupportedException(method.Name)
                }));
            Registrations.AddSingleton<IPricingVendorDirectoryApi>(services => services.GetRequiredService<IPricingQueryApi>())
                .AddSingleton<IPricingAvailabilityApi>(services => services.GetRequiredService<IPricingQueryApi>())
                .AddSingleton<IPricingOfferApi>(services => services.GetRequiredService<IPricingQueryApi>())
                .AddSingleton<IPricingCoverageApi>(services => services.GetRequiredService<IPricingQueryApi>());
            Services = Registrations.BuildServiceProvider();
        }

        public static async Task<Scenario> CreateAsync()
        {
            string? sql = Environment.GetEnvironmentVariable("ORDERPRO_CATALOG_COMMAND_TEST_SQL");
            if (sql is null && Environment.GetEnvironmentVariable("ORDERPRO_CATALOG_COMMAND_TEST_LOCALDB") != "1")
            {
                Assert.Skip("Enable disposable Catalog LocalDB tests.");
            }

            string connection = new SqlConnectionStringBuilder(sql ?? @"Server=(localdb)\MSSQLLocalDB;Integrated Security=true")
            {
                InitialCatalog = $"OrderProCatalogP1_{Guid.NewGuid():N}",
                TrustServerCertificate = true
            }.ConnectionString;
            var scenario = new Scenario(connection);
            try
            {
                await scenario.ReadAsync(db => db.Database.EnsureCreatedAsync(scenario.Token));
                await using AsyncServiceScope scope = scenario.Services.CreateAsyncScope();
                Category category = Category.Create(scenario.CategoryId, "Fixture category", "fixture-category", null, DateTime.UnixEpoch).Value;
                scope.ServiceProvider.GetRequiredService<ICategoryCommandRepository>().Add(category);
                await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(scenario.Token);
                return scenario;
            }
            catch
            {
                await scenario.DisposeAsync();
                throw;
            }
        }

        public CreateProductCommand ProductCommand(string key) =>
            new($"Product {key}", $"slug-{key}", $"sku-{key}", "Piece", 1, 10, 1, 1, 15, key, CategoryIds: [CategoryId], VendorId: VendorId);

        public async Task<Result<Guid>> SendAsync(IRequest<Result<Guid>> command, CancellationToken? token = null)
        {
            await using AsyncServiceScope scope = Services.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<ISender>().Send(command, token ?? Token);
        }

        public async Task ReadAsync(Func<CatalogDbContext, Task> action)
        {
            await using AsyncServiceScope scope = Services.CreateAsyncScope();
            await action(scope.ServiceProvider.GetRequiredService<CatalogDbContext>());
        }

        public async ValueTask DisposeAsync()
        {
            try
            {
                await ReadAsync(async db =>
                {
                    await db.Database.EnsureDeletedAsync(CancellationToken.None);
                    Assert.False(await db.Database.CanConnectAsync(CancellationToken.None));
                });
            }
            finally
            {
                await Services.DisposeAsync();
            }
        }

        private async Task<string?> MoveImageAsync(string source)
        {
            Assert.Equal("temp/sample.jpg", source);
            ImageMoves++;
            await ReadAsync(async db => ProductWasCommittedWhenImageMoved =
                await db.Set<IdempotencyRecord>().AnyAsync(row => row.IdempotencyKey == "product", Token));
            return "product/sample.jpg";
        }
    }

    private static T Stub<T>(Func<MethodInfo, object?[], object?> invoke) where T : class
    {
        T dependency = DispatchProxy.Create<T, PublicApiStub>();
        ((PublicApiStub)(object)dependency).Handler = invoke;
        return dependency;
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1852", Justification = "DispatchProxy generates the derived type.")]
    internal class PublicApiStub : DispatchProxy
    {
        public Func<MethodInfo, object?[], object?> Handler { get; set; } = null!;

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            Handler(targetMethod!, args ?? []);
    }

    private sealed class TestClock : IDateTimeProvider
    {
        public DateTime UtcNow => DateTime.UnixEpoch;
        public DateTime Now => UtcNow;
    }

    private sealed class SaveProbe(Scenario scenario) : SaveChangesInterceptor
    {
        private readonly TaskCompletionSource _alertWritesReady = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _alertWriters;
        public override ValueTask<int> SavedChangesAsync(
            SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
        {
            if (scenario.FailAfterProductWrite && result > 0)
            {
                scenario.FailAfterProductWrite = false;
                throw new DbUpdateException("Injected failure after writing the product.");
            }

            return ValueTask.FromResult(result);
        }

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (scenario.FailBeforeBrandWrite && eventData.Context!.ChangeTracker.Entries<Brand>().Any(entry => entry.State == EntityState.Added))
            {
                scenario.FailBeforeBrandWrite = false;
                throw new DbUpdateException("Injected brand save failure.");
            }

            if (scenario.FailBeforeAlertWrite && eventData.Context!.ChangeTracker.Entries<ProductStockAlert>()
                .Any(entry => entry.State == EntityState.Added))
            {
                scenario.FailBeforeAlertWrite = false;
                throw new DbUpdateException("Injected alert save failure.");
            }

            if (scenario.SynchronizeAlertWrites && eventData.Context!.ChangeTracker.Entries<ProductStockAlert>()
                .Any(entry => entry.State == EntityState.Added))
            {
                if (Interlocked.Increment(ref _alertWriters) == 2)
                {
                    _alertWritesReady.TrySetResult();
                }

                await _alertWritesReady.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken);
            }

            return result;
        }
    }
}
