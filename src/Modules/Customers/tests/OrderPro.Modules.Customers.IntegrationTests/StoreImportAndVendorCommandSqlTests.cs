using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.Modules.Customers.Application.Integrations.Pricing;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using OrderPro.Modules.Customers.Application.Customers.Commands.GrantCustomerMembership;
using OrderPro.Modules.Customers.Application.Stores.Commands.ImportStores;
using OrderPro.Modules.Customers.Application.Stores.Commands.ImportStoreVendorBranches;
using OrderPro.Modules.Customers.Application.Stores.Commands.MapStoreVendorBranch;
using OrderPro.Modules.Customers.Application.Stores.Commands.RemoveStoreVendorBranch;
using OrderPro.Modules.Customers.Application.VendorBranchAccessRequests.Commands.Create;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.Stores.StoreVendorBranches;
using OrderPro.Modules.Customers.Domain.VendorBranchAccessRequests;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Fact]
    public Task Vendor_access_request_rejects_an_existing_store_owned_by_another_customer() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            (Guid customer, _, Guid otherStore) = await SeedCustomerAndStoresAsync(provider, ct, includeOtherCustomer: true);
            IPricingQueryApi pricing = provider.GetRequiredService<IPricingQueryApi>();
            Guid vendor = Assert.Single(await pricing.GetVendorsAsync(ct)).Id;
            var user = Guid.NewGuid();
            Assert.True((await SendCommandAsync(provider, new GrantCustomerMembershipCommand(user, customer), ct)).IsSuccess);
            var request = new CreateVendorBranchAccessRequestCommand(user, customer, otherStore, vendor);
            Assert.Equal(StoreErrors.NotFound(otherStore), (await SendCommandAsync(provider, request, ct)).Error);

            await VerifyCommandStateAsync(provider, async db =>
            {
                Assert.Empty(await db.Set<VendorBranchAccessRequest>().ToListAsync(ct));
                Assert.Empty(await db.Set<OutboxMessage>().ToListAsync(ct));
                Assert.Empty(await db.Set<IdempotencyRecord>().ToListAsync(ct));
            });
        }, services =>
        {
            IPricingQueryApi pricing = DispatchProxy.Create<IPricingQueryApi, StoreRegistrationSqlTests.PricingStub>();
            ((StoreRegistrationSqlTests.PricingStub)pricing).Vendors = [new(Guid.NewGuid(), "VENDOR", "Vendor", true)];
            services.AddSingleton(pricing).AddSingleton<IPricingVendorDirectoryApi>(pricing);
        });

    [Fact]
    public Task Rejected_store_import_update_leaves_owner_and_identity_unchanged_and_can_be_retried() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            (Guid customer, Guid store, Guid unrelated) = await SeedCustomerAndStoresAsync(provider, ct, includeOtherCustomer: true);
            Guid otherCustomer = Guid.Empty;
            await VerifyCommandStateAsync(provider, async db =>
                otherCustomer = (await db.Set<Store>().SingleAsync(row => row.Id == unrelated, ct)).CustomerId);
            var rejected = new ImportStoreItem(store, ImportStoreActions.Update, "move-store", otherCustomer, "Moved store", "MOVED", DiscountPercent: 101m);
            var accepted = new ImportStoreItem(Guid.NewGuid(), ImportStoreActions.Upsert, "new-store", customer, "Accepted", "ACCEPTED");
            ImportStoresResult mixed = (await SendCommandAsync(provider, new ImportStoresCommand([rejected, accepted]), ct)).Value;
            Assert.Collection(mixed.Results,
                row => Assert.Equal(new ImportStoreItemResult(rejected.Id, false, StoreErrors.InvalidDiscountPercent.Code), row),
                row => Assert.Equal(new ImportStoreItemResult(accepted.Id, true), row));
            await VerifyCommandStateAsync(provider, async db =>
            {
                Store saved = await db.Set<Store>().SingleAsync(row => row.Id == store, ct);
                Assert.Equal((customer, "Command test store", "TEST", 0m), (saved.CustomerId, saved.Name, saved.Code, saved.DiscountPercent));
                Assert.Equal("ACCEPTED", (await db.Set<Store>().SingleAsync(row => row.Id == accepted.Id, ct)).Code);
            });

            ImportStoreItem corrected = rejected with { DiscountPercent = 10m };
            for (int attempt = 0; attempt < 2; attempt++)
            {
                ImportStoresResult retry = (await SendCommandAsync(provider, new ImportStoresCommand([rejected, corrected]), ct)).Value;
                Assert.Collection(retry.Results, row => Assert.False(row.Succeeded), row => Assert.True(row.Succeeded, row.ErrorCode));
            }
            await VerifyCommandStateAsync(provider, async db =>
            {
                Store saved = await db.Set<Store>().SingleAsync(row => row.Id == store, ct);
                Assert.Equal((otherCustomer, corrected.Name, corrected.Code, 10m), (saved.CustomerId, saved.Name, saved.Code, saved.DiscountPercent));
                Assert.Equal(3, await db.Set<Store>().CountAsync(ct));
                Assert.Empty(await db.Set<OutboxMessage>().ToListAsync(ct));
                List<IdempotencyRecord> receipts = await db.Set<IdempotencyRecord>().ToListAsync(ct);
                Assert.Equal(2, receipts.Count);
                Assert.All(receipts, row => Assert.Equal(("customers.import-store", 2), (row.OperationName, row.ResultVersion)));
            });
        });

    [Fact]
    public Task Bulk_store_import_updates_existing_stores_and_archives_by_customer_code_without_affecting_other_rows() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            (Guid customer, Guid store, Guid unrelated) = await SeedCustomerAndStoresAsync(provider, ct, includeOtherCustomer: true);
            var update = new ImportStoreItem(store, ImportStoreActions.Update, "store-import-update", customer, "Updated by import", "TEST");
            var insert = new ImportStoreItem(Guid.NewGuid(), ImportStoreActions.Upsert, "store-import-create", customer, "Imported", "IMPORT");
            ImportStoreItem rejected = insert with { Id = Guid.NewGuid(), IdempotencyKey = "store-import-missing", CustomerId = Guid.NewGuid() };

            Result<ImportStoresResult> result = await SendCommandAsync(provider, new ImportStoresCommand([update, insert, rejected]), ct);
            Assert.Collection(result.Value.Results,
                row => Assert.Equal(new ImportStoreItemResult(update.Id, true), row),
                row => Assert.Equal(new ImportStoreItemResult(insert.Id, true), row),
                row => Assert.Equal(new ImportStoreItemResult(rejected.Id, false, StoreErrors.CustomerNotFound.Code), row));
            await VerifyCommandStateAsync(provider, async db =>
            {
                Assert.Equal(3, await db.Set<Store>().CountAsync(ct));
                Assert.Equal(update.Name, (await db.Set<Store>().SingleAsync(row => row.Id == store, ct)).Name);
                Store saved = await db.Set<Store>().SingleAsync(row => row.Id == insert.Id, ct);
                Assert.Equal((customer, insert.Name, insert.Code, true), (saved.CustomerId, saved.Name, saved.Code, saved.IsActive));
            });

            ImportStoreItem archive = insert with { Id = Guid.NewGuid(), Action = ImportStoreActions.Archive, IdempotencyKey = "archive-code" };
            Assert.True(Assert.Single((await SendCommandAsync(provider, new ImportStoresCommand([archive]), ct)).Value.Results).Succeeded);
            await VerifyCommandStateAsync(provider, async db =>
            {
                Store saved = await db.Set<Store>().SingleAsync(row => row.Id == insert.Id, ct);
                Assert.False(saved.IsActive);
                Assert.True((await db.Set<Store>().SingleAsync(row => row.Id == unrelated, ct)).IsActive);
                Assert.False(await db.Set<Store>().AnyAsync(row => row.Id == archive.Id, ct));
            });
        });

    [Fact]
    public Task Vendor_branch_mapping_and_bulk_import_preserve_one_mapping_per_vendor_and_scope_removal_to_its_store()
    {
        var vendor = Guid.NewGuid();
        var mappedBranch = Guid.NewGuid();
        var importedBranch = Guid.NewGuid();
        var otherVendor = Guid.NewGuid();
        var pricing = new CommandVendorBranches(
        [
            new(mappedBranch, "Manual branch", "MANUAL", vendor, "Vendor"),
            new(importedBranch, "Imported branch", "IMPORT", otherVendor, "Other vendor")
        ]);
        return WithDatabaseAsync(async (provider, ct) =>
        {
            (_, Guid store, Guid otherStore) = await SeedCustomerAndStoresAsync(provider, ct, includeOtherCustomer: true);
            var map = new MapStoreVendorBranchCommand(store, vendor, mappedBranch, vendor, "manual-map");
            Assert.Equal(StoreErrors.VendorBranchMismatch,
                (await SendCommandAsync(provider, map with { VendorBranchId = importedBranch }, ct)).Error);
            Guid mapping = (await SendCommandAsync(provider, map, ct)).Value;
            Assert.Equal(mapping, (await SendCommandAsync(provider, map, ct)).Value);
            Assert.Equal(StoreErrors.VendorBranchDuplicate,
                (await SendCommandAsync(provider, map with { IdempotencyKey = "duplicate-map" }, ct)).Error);

            var import = new ImportStoreVendorBranchItem(Guid.NewGuid(), ImportStoreVendorBranchActions.Upsert, "bulk-map", store, otherVendor, importedBranch);
            ImportStoreVendorBranchItem rejected = import with { Id = Guid.NewGuid(), IdempotencyKey = "bulk-map-invalid", VendorId = vendor };
            var importRequest = new ImportStoreVendorBranchesCommand([import, rejected]);
            Assert.Collection((await SendCommandAsync(provider, importRequest, ct)).Value.Results,
                row => Assert.Equal(new ImportStoreVendorBranchItemResult(import.Id, true), row),
                row => Assert.Equal(new ImportStoreVendorBranchItemResult(rejected.Id, false, StoreErrors.VendorBranchMismatch.Code), row));
            Assert.True(Assert.Single((await SendCommandAsync(provider, new ImportStoreVendorBranchesCommand([import]), ct)).Value.Results).Succeeded);
            Assert.Equal(StoreErrors.VendorBranchMappingNotFound,
                (await SendCommandAsync(provider, new RemoveStoreVendorBranchCommand(otherStore, mapping), ct)).Error);
            await VerifyCommandStateAsync(provider, async db =>
            {
                Assert.Equal(2, await db.Set<StoreVendorBranch>().CountAsync(ct));
                StoreVendorBranch manual = await db.Set<StoreVendorBranch>().SingleAsync(row => row.Id == mapping, ct);
                Assert.Equal((store, vendor, mappedBranch), (manual.StoreId, manual.VendorId, manual.VendorBranchId));
                StoreVendorBranch bulk = await db.Set<StoreVendorBranch>().SingleAsync(row => row.Id == import.Id, ct);
                Assert.Equal((store, otherVendor, importedBranch), (bulk.StoreId, bulk.VendorId, bulk.VendorBranchId));
                List<IdempotencyRecord> receipts = await db.Set<IdempotencyRecord>().ToListAsync(ct);
                Assert.Equal(2, receipts.Count);
                Assert.Equal(mapping, Assert.Single(receipts, row => row.IdempotencyKey == "manual-map").ResourceId);
                Assert.Equal(2, Assert.Single(receipts, row => row.IdempotencyKey == "bulk-map").ResultVersion);
            });

            Assert.True((await SendCommandAsync(provider, new RemoveStoreVendorBranchCommand(store, mapping), ct)).IsSuccess);
            await VerifyCommandStateAsync(provider, async db =>
                Assert.Equal(import.Id, (await db.Set<StoreVendorBranch>().SingleAsync(ct)).Id));
            ImportStoreVendorBranchItem archive = import with { Action = ImportStoreVendorBranchActions.Archive, IdempotencyKey = "archive-map" };
            Assert.True(Assert.Single((await SendCommandAsync(provider, new ImportStoreVendorBranchesCommand([archive]), ct)).Value.Results).Succeeded);
            await VerifyCommandStateAsync(provider, async db => Assert.Empty(await db.Set<StoreVendorBranch>().ToListAsync(ct)));
        }, services => services.AddSingleton<IPricingClient>(pricing));
    }

    [Fact]
    public Task Repeating_a_pending_vendor_access_request_leaves_one_committed_request()
    {
        var vendor = Guid.NewGuid();
        IPricingQueryApi pricing = DispatchProxy.Create<IPricingQueryApi, StoreRegistrationSqlTests.PricingStub>();
        ((StoreRegistrationSqlTests.PricingStub)pricing).Vendors = [new(vendor, "VENDOR", "Vendor", true)];
        return WithDatabaseAsync(async (provider, ct) =>
        {
            (Guid customer, Guid store, _) = await SeedCustomerAndStoresAsync(provider, ct);
            var user = Guid.NewGuid();
            Assert.True((await SendCommandAsync(provider, new GrantCustomerMembershipCommand(user, customer), ct)).IsSuccess);
            var request = new CreateVendorBranchAccessRequestCommand(user, customer, store, vendor);
            Assert.Equal(StoreErrors.VendorNotFound,
                (await SendCommandAsync(provider, request with { VendorId = Guid.NewGuid() }, ct)).Error);
            Assert.Equal(StoreErrors.CustomerNotFound,
                (await SendCommandAsync(provider, request with { CustomerId = Guid.NewGuid() }, ct)).Error);
            Result<Guid> created = await SendCommandAsync(provider, request, ct);
            Assert.True(created.IsSuccess, created.Error.Code);
            Assert.Equal(VendorBranchAccessRequestErrors.PendingRequestAlreadyExists,
                (await SendCommandAsync(provider, request, ct)).Error);
            await VerifyCommandStateAsync(provider, async db =>
            {
                VendorBranchAccessRequest persisted = await db.Set<VendorBranchAccessRequest>().SingleAsync(ct);
                Assert.Equal(created.Value, persisted.Id);
                Assert.Equal((customer, store, vendor, VendorBranchAccessRequestStatus.Pending),
                    (persisted.CustomerId, persisted.StoreId, persisted.VendorId, persisted.Status));
            });
        }, services => services.AddSingleton(pricing).AddSingleton<IPricingVendorDirectoryApi>(pricing));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public Task Concurrent_vendor_access_requests_have_one_winner_and_pending_duplicates(int callers)
    {
        var vendor = Guid.NewGuid();
        IPricingQueryApi pricing = DispatchProxy.Create<IPricingQueryApi, StoreRegistrationSqlTests.PricingStub>();
        var pricingFixture = (StoreRegistrationSqlTests.PricingStub)pricing;
        pricingFixture.Vendors = [new(vendor, "VENDOR", "Vendor", true)];
        return WithDatabaseAsync(async (provider, ct) =>
        {
            for (int attempt = 0; attempt < 3; attempt++)
            {
                (Guid customer, Guid store, _) = await SeedCustomerAndStoresAsync(provider, ct);
                using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
                deadline.CancelAfter(TimeSpan.FromSeconds(20));
                var user = Guid.NewGuid();
                Assert.True((await SendCommandAsync(provider, new GrantCustomerMembershipCommand(user, customer), ct)).IsSuccess);
                var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                int arrived = 0;
                pricingFixture.OnVendorLookup = token =>
                {
                    if (Interlocked.Increment(ref arrived) == callers)
                    {
                        ready.TrySetResult();
                    }

                    return ready.Task.WaitAsync(token);
                };

                var request = new CreateVendorBranchAccessRequestCommand(user, customer, store, vendor);
                Result<Guid>[] outcomes = await Task.WhenAll(Enumerable.Range(0, callers)
                    .Select(_ => SendCommandAsync(provider, request, deadline.Token)));
                Guid winner = Assert.Single(outcomes, outcome => outcome.IsSuccess).Value;
                Assert.All(outcomes.Where(outcome => outcome.IsFailure),
                    outcome => Assert.Equal(VendorBranchAccessRequestErrors.PendingRequestAlreadyExists, outcome.Error));
                await VerifyCommandStateAsync(provider, async db =>
                {
                    VendorBranchAccessRequest saved = await db.Set<VendorBranchAccessRequest>().SingleAsync(row => row.StoreId == store, ct);
                    Assert.Equal((winner, vendor, VendorBranchAccessRequestStatus.Pending), (saved.Id, saved.VendorId, saved.Status));
                });
            }
        }, services => services.AddSingleton(pricing).AddSingleton<IPricingVendorDirectoryApi>(pricing));
    }

    private sealed class CommandVendorBranches(IReadOnlyList<VendorBranchLookup> branches) : IPricingClient
    {
        public Task<IReadOnlyList<VendorResponse>> GetVendorsAsync(
            IReadOnlyCollection<Guid> vendorIds, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<VendorBranchLookup>> GetVendorBranchesAsync(
            IReadOnlyCollection<Guid> vendorBranchIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<VendorBranchLookup>>([.. branches.Where(branch => vendorBranchIds.Contains(branch.Id))]);

        public Task<IReadOnlyList<ActiveVendorCatalogItem>> ListActiveVendorsAsync(CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
