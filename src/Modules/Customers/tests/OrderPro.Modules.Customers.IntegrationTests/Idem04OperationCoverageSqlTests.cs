using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Application.Customers.Commands.CreateCustomer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.Modules.Customers.Application.CustomerCategories.Commands.Create;
using OrderPro.Modules.Customers.Application.Customers.Commands.AssignCustomerCategory;
using OrderPro.Modules.Customers.Application.Customers.Commands.ImportCustomers;
using OrderPro.Modules.Customers.Application.Geography.Cities.Commands.Create;
using OrderPro.Modules.Customers.Application.Geography.Countries.Commands.Create;
using OrderPro.Modules.Customers.Application.Geography.Provinces.Commands.Create;
using OrderPro.Modules.Customers.Application.Integrations.Ordering;
using OrderPro.Modules.Customers.Application.Integrations.Pricing;
using OrderPro.Modules.Customers.Application.StoreCategories.Commands.Create;
using OrderPro.Modules.Customers.Application.Stores.Commands.AssignStoreCategories;
using OrderPro.Modules.Customers.Application.Stores.Commands.ImportStores;
using OrderPro.Modules.Customers.Application.Stores.Commands.ImportStoreVendorBranches;
using OrderPro.Modules.Customers.Domain.Countries;
using OrderPro.Modules.Customers.Domain.CustomerCategories;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerCategoryMemberships;
using OrderPro.Modules.Customers.Domain.Provinces;
using OrderPro.Modules.Customers.Domain.Provinces.Cities;
using OrderPro.Modules.Customers.Domain.StoreCategories;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.Stores.StoreCategoryMemberships;
using OrderPro.Modules.Customers.Domain.Stores.StoreVendorBranches;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Fact]
    public Task Idem04_import_items_replay_without_mutation_after_newer_changes_and_reject_changed_payload() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            var first = new ImportCustomerItem(Guid.NewGuid(), ImportCustomerActions.Upsert, "original", "IDEM-04", "Original");
            ImportCustomerItem identical = first with { IdempotencyKey = " ORIGINAL " };
            ImportCustomerItem changedSameKey = first with { Name = "Different payload" };
            var retry = new ImportCustomersCommand([first, identical, changedSameKey]);
            ImportCustomersResult[] concurrent = [.. (await Task.WhenAll(SendCommandAsync(provider, retry, ct), SendCommandAsync(provider, retry, ct))).Select(result => result.Value)];
            Assert.All(concurrent, result => Assert.Collection(result.Results,
                row => Assert.True(row.Succeeded, row.ErrorCode),
                row => Assert.True(row.Succeeded, row.ErrorCode),
                row => Assert.Equal(CustomerErrors.IdempotencyConflict.Code, row.ErrorCode)));
            IdempotencyRecord original = null!;
            await VerifyCommandStateAsync(provider, async db =>
            {
                Customer row = await db.Set<Customer>().SingleAsync(ct);
                Assert.Equal((first.Id, first.Name), (row.Id, row.Name));
                original = await db.Set<IdempotencyRecord>().SingleAsync(ct);
                Assert.Equal((2, "original"), (original.ResultVersion, original.IdempotencyKey));
                Assert.NotNull(original.CompletedAtUtc);
            });

            ImportCustomerItem update = first with { Action = ImportCustomerActions.Update, Name = "Newer", IdempotencyKey = "next" };
            Assert.True(Assert.Single((await SendCommandAsync(provider, new ImportCustomersCommand([update]), ct)).Value.Results).Succeeded);
            byte[] version = [];
            await VerifyCommandStateAsync(provider, async db => version = (await db.Set<Customer>().SingleAsync(ct)).RowVersion.ToArray());
            Assert.True(Assert.Single((await SendCommandAsync(provider, new ImportCustomersCommand([first]), ct)).Value.Results).Succeeded);
            await VerifyCommandStateAsync(provider, async db =>
            {
                Customer row = await db.Set<Customer>().SingleAsync(ct);
                Assert.Equal("Newer", row.Name);
                Assert.Equal(version, row.RowVersion);
                Assert.Equal(2, await db.Set<IdempotencyRecord>().CountAsync(ct));
                IdempotencyRecord stored = await db.Set<IdempotencyRecord>().SingleAsync(x => x.Id == original.Id, ct);
                Assert.Equal((original.Fingerprint, original.CompletedAtUtc), (stored.Fingerprint, stored.CompletedAtUtc));
            });
        });

    [Fact]
    public Task Idem04_store_and_vendor_import_replay_preserves_newer_state_and_skips_pricing()
    {
        var vendor = Guid.NewGuid();
        var branch = Guid.NewGuid();
        var pricing = new GuardedImportPricing(new VendorBranchLookup(branch, "Branch", "B", vendor, "Vendor"));
        return WithDatabaseAsync(async (provider, ct) =>
        {
            (Guid customer, Guid store, _) = await SeedCustomerAndStoresAsync(provider, ct);
            var first = new ImportStoreItem(store, ImportStoreActions.Update, "store-original", customer, "Initial", "TEST");
            ImportStoreItem later = first with { IdempotencyKey = "store-next", Name = "Newer" };
            Assert.True(Assert.Single((await SendCommandAsync(provider, new ImportStoresCommand([first]), ct)).Value.Results).Succeeded);
            Assert.True(Assert.Single((await SendCommandAsync(provider, new ImportStoresCommand([later]), ct)).Value.Results).Succeeded);
            Assert.True(Assert.Single((await SendCommandAsync(provider, new ImportStoresCommand([first]), ct)).Value.Results).Succeeded);
            Assert.Equal(CustomerErrors.IdempotencyConflict.Code, Assert.Single((await SendCommandAsync(provider,
                new ImportStoresCommand([first with { Name = "Wrong" }]), ct)).Value.Results).ErrorCode);

            var link = new ImportStoreVendorBranchItem(Guid.NewGuid(), ImportStoreVendorBranchActions.Upsert, "link", store, vendor, branch);
            var command = new ImportStoreVendorBranchesCommand([link, link]);
            Result<ImportStoreVendorBranchesResult>[] concurrent = await Task.WhenAll(SendCommandAsync(provider, command, ct), SendCommandAsync(provider, command, ct));
            Assert.All(concurrent, result => Assert.All(result.Value.Results, item => Assert.True(item.Succeeded, item.ErrorCode)));
            pricing.RejectLookup = true;
            Assert.True(Assert.Single((await SendCommandAsync(provider, new ImportStoreVendorBranchesCommand([link]), ct)).Value.Results).Succeeded);
            Assert.Equal(CustomerErrors.IdempotencyConflict.Code, Assert.Single((await SendCommandAsync(provider,
                new ImportStoreVendorBranchesCommand([link with { VendorId = Guid.NewGuid() }]), ct)).Value.Results).ErrorCode);
            ImportStoreVendorBranchItem archive = link with { Action = ImportStoreVendorBranchActions.Archive, IdempotencyKey = "link-archive" };
            Assert.True(Assert.Single((await SendCommandAsync(provider, new ImportStoreVendorBranchesCommand([archive]), ct)).Value.Results).Succeeded);
            Assert.True(Assert.Single((await SendCommandAsync(provider, new ImportStoreVendorBranchesCommand([link]), ct)).Value.Results).Succeeded);
            await VerifyCommandStateAsync(provider, async db =>
            {
                Assert.Equal("Newer", (await db.Set<Store>().SingleAsync(ct)).Name);
                Assert.Empty(await db.Set<StoreVendorBranch>().ToListAsync(ct));
                List<IdempotencyRecord> receipts = await db.Set<IdempotencyRecord>().ToListAsync(ct);
                Assert.Equal(4, receipts.Count);
                Assert.All(receipts, row => Assert.Equal((2, true), (row.ResultVersion, row.CompletedAtUtc.HasValue)));
            });
        }, services => services.AddSingleton<IPricingClient>(pricing));
    }

    [Fact]
    public Task Idem04_natural_key_creates_and_assignments_are_serializable_without_new_client_keys() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            var countryCommand = new CreateCountryCommand("Country idem04", "ID4");
            Result<int>[] countries = await Task.WhenAll(SendCommandAsync(provider, countryCommand, ct), SendCommandAsync(provider, countryCommand, ct));
            Result<int> country = Assert.Single(countries, result => result.IsSuccess);
            Assert.Equal(CountryErrors.NameAlreadyExists(countryCommand.Name), Assert.Single(countries, result => result.IsFailure).Error);

            var provinceCommand = new CreateProvinceCommand(country.Value, "Province idem04", "I4");
            Result<int>[] provinces = await Task.WhenAll(SendCommandAsync(provider, provinceCommand, ct), SendCommandAsync(provider, provinceCommand, ct));
            Result<int> province = Assert.Single(provinces, result => result.IsSuccess);
            Assert.Equal(ProvinceErrors.NameAlreadyExists(provinceCommand.Name), Assert.Single(provinces, result => result.IsFailure).Error);

            var cityCommand = new CreateCityCommand(province.Value, "City idem04");
            Result<int>[] cities = await Task.WhenAll(SendCommandAsync(provider, cityCommand, ct), SendCommandAsync(provider, cityCommand, ct));
            Assert.True(Assert.Single(cities, result => result.IsSuccess).Value > 0);
            Assert.Equal(CityErrors.NameAlreadyExists(cityCommand.Name), Assert.Single(cities, result => result.IsFailure).Error);

            var customerCategoryCommand = new CreateCustomerCategoryCommand("Category", "idem04", "", "#123456");
            Result<Guid>[] customerCategories = await Task.WhenAll(SendCommandAsync(provider, customerCategoryCommand, ct),
                SendCommandAsync(provider, customerCategoryCommand, ct));
            Guid customerCategory = Assert.Single(customerCategories, result => result.IsSuccess).Value;
            Assert.Equal(CustomerCategoryErrors.SlugAlreadyExists("idem04"), Assert.Single(customerCategories, result => result.IsFailure).Error);

            var storeCategoryCommand = new CreateStoreCategoryCommand("Category", 0m, true);
            Result<Guid>[] storeCategories = await Task.WhenAll(SendCommandAsync(provider, storeCategoryCommand, ct),
                SendCommandAsync(provider, storeCategoryCommand, ct));
            Guid storeCategory = Assert.Single(storeCategories, result => result.IsSuccess).Value;
            Assert.Equal(StoreCategoryErrors.NameAlreadyExists("Category"), Assert.Single(storeCategories, result => result.IsFailure).Error);

            (Guid customer, Guid store, _) = await SeedCustomerAndStoresAsync(provider, ct);
            var assignCustomer = new AssignCustomerCategoryCommand(customer, [customerCategory]);
            var assignStore = new AssignStoreCategoriesCommand(store, [storeCategory]);
            Assert.All(await Task.WhenAll(SendCommandAsync(provider, assignCustomer, ct), SendCommandAsync(provider, assignCustomer, ct)),
                result => Assert.True(result.IsSuccess, result.Error.Code));
            Assert.All(await Task.WhenAll(SendCommandAsync(provider, assignStore, ct), SendCommandAsync(provider, assignStore, ct)),
                result => Assert.True(result.IsSuccess, result.Error.Code));
            await VerifyCommandStateAsync(provider, async db =>
            {
                Assert.Equal(1, await db.Set<Country>().CountAsync(ct));
                Assert.Equal(1, await db.Set<Province>().CountAsync(ct));
                Assert.Equal(1, await db.Set<City>().CountAsync(ct));
                Assert.Equal(1, await db.Set<CustomerCategory>().CountAsync(ct));
                Assert.Equal(1, await db.Set<StoreCategory>().CountAsync(ct));
                Assert.Equal(1, await db.Set<CustomerCategoryMembership>().CountAsync(ct));
                Assert.Equal(1, await db.Set<StoreCategoryMembership>().CountAsync(ct));
                Assert.Empty(await db.Set<IdempotencyRecord>().ToListAsync(ct));
            });
        }, services => services.AddSingleton<IOrderingMethodsClient>(new CommandOrderingStub()));

    [Fact]
    public Task Idem04_different_request_keys_cannot_concurrently_create_duplicate_customer_codes() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            var actor = Guid.NewGuid();
            var request = new CreateCustomerCommand(actor, "IDEM04CODE", "Concurrent customer", "one", "", "");
            Result<Guid>[] outcomes = await Task.WhenAll(SendCommandAsync(provider, request, ct),
                SendCommandAsync(provider, request with { IdempotencyKey = "two" }, ct));
            Guid created = Assert.Single(outcomes, result => result.IsSuccess).Value;
            Assert.Equal(CustomerErrors.CodeAlreadyExists("IDEM04CODE"), Assert.Single(outcomes, result => result.IsFailure).Error);
            await VerifyCommandStateAsync(provider, async db =>
            {
                Assert.Equal(created, (await db.Set<Customer>().SingleAsync(ct)).Id);
                Assert.Equal(created, (await db.Set<IdempotencyRecord>().SingleAsync(ct)).ResourceId);
            });
        });

    [Fact]
    public Task Idem04_partial_batch_cannot_replay_staged_memory_in_another_transaction_attempt() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            IServiceProvider services = scope.ServiceProvider;
            IBusinessIdempotency<CustomersWriteModule> executor = services.GetRequiredService<IBusinessIdempotency<CustomersWriteModule>>();
            ICustomersUnitOfWork uow = services.GetRequiredService<ICustomersUnitOfWork>();
            ITransactionExecutor<ICustomersUnitOfWork> transactions = services.GetRequiredService<ITransactionExecutor<ICustomersUnitOfWork>>();
            var batch = new IdempotencyBatch<CustomersWriteModule>();
            IdempotencyOperation<CustomersWriteModule> operation = new("customers.fixture-batch", "key", BusinessIdempotencyFingerprint.ComputeVersion2("payload"));
            IdempotencyExecution<CustomersWriteModule, Result> definition =
                IdempotencyExecution<CustomersWriteModule>.Receipt(operation, IdempotencyStorage.NoResponse());
            Result rejected = await transactions.ExecuteAsync(uow, async token =>
            {
                IdempotencyBatchResult<Result> first = await executor.ExecuteAsync(definition, batch,
                    _ => Task.FromResult(Result.Failure(CustomerErrors.IdempotencyConflict)), token);
                Assert.False(first.Outcome.IsSuccess);
                Assert.False(first.RequiresCommit);
                IdempotencyBatchResult<Result> corrected = await executor.ExecuteAsync(definition, batch,
                    _ => Task.FromResult(Result.Success()), token);
                Assert.True(corrected.Outcome.IsSuccess);
                Assert.True(corrected.RequiresCommit);
                IdempotencyBatchResult<Result> duplicate = await executor.ExecuteAsync(definition, batch,
                    _ => throw new InvalidOperationException("Staged replay cannot execute again."), token);
                Assert.True(duplicate.Outcome.IsSuccess);
                Assert.True(duplicate.RequiresCommit);
                return Result.Failure(CustomerErrors.IdempotencyConflict);
            }, TransactionIsolation.Serializable, ct);
            Assert.False(rejected.IsSuccess);
            await VerifyCommandStateAsync(provider, async db => Assert.Empty(await db.Set<IdempotencyRecord>().ToListAsync(ct)));
            await Assert.ThrowsAsync<InvalidOperationException>(() => transactions.ExecuteAsync(uow, async token =>
                (await executor.ExecuteAsync(definition, batch, _ => throw new InvalidOperationException("Stale batch cannot execute."), token)).Outcome,
                TransactionIsolation.Serializable, ct));

            Result committed = await transactions.ExecuteAsync(uow, async token =>
                (await executor.ExecuteAsync(definition, new IdempotencyBatch<CustomersWriteModule>(), _ => Task.FromResult(Result.Success()), token)).Outcome,
                TransactionIsolation.Serializable, ct);
            Assert.True(committed.IsSuccess);
            await VerifyCommandStateAsync(provider, async db =>
                Assert.NotNull((await db.Set<IdempotencyRecord>().SingleAsync(ct)).CompletedAtUtc));
        });


    private sealed class GuardedImportPricing(VendorBranchLookup branch) : IPricingClient
    {
        public bool RejectLookup { get; set; }

        public Task<IReadOnlyList<VendorResponse>> GetVendorsAsync(IReadOnlyCollection<Guid> vendorIds, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<VendorBranchLookup>> GetVendorBranchesAsync(IReadOnlyCollection<Guid> vendorBranchIds, CancellationToken cancellationToken = default)
        {
            if (RejectLookup)
            {
                throw new InvalidOperationException("Replay must not call Pricing.");
            }
            return Task.FromResult<IReadOnlyList<VendorBranchLookup>>(vendorBranchIds.Contains(branch.Id) ? [branch] : []);
        }

        public Task<IReadOnlyList<ActiveVendorCatalogItem>> ListActiveVendorsAsync(CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
