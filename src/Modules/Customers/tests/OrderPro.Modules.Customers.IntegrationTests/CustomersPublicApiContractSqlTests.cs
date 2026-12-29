using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Export.Queries.ExportCustomersMasterData;
using OrderPro.Modules.Customers.Application.Integrations.Pricing;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerMemberships;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.Stores.StoreVendorBranches;
using OrderPro.Modules.Customers.PublicApi;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Fact]
    public Task Directory_facade_maps_lookup_rows_and_empty_results_from_SQL() =>
        WithQueryCoverageAsync(async (provider, seed, ct) =>
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            ICustomerDirectoryApi api = scope.ServiceProvider.GetRequiredService<ICustomerDirectoryApi>();
            var missing = Guid.NewGuid();
            Assert.Equal(new KeyValuePair<Guid, string>(seed.Customer, "Kian Customer"),
                Assert.Single(await api.GetCustomerNamesAsync([seed.Customer, seed.Customer, missing], ct)));
            Assert.Equal("Kian Customer", (await api.LookupCustomerNamesAsync([seed.Customer], ct)).Value[seed.Customer]);
            Assert.Equal("کیان Market", (await api.GetStoreNamesAsync([seed.Store, missing], ct))[seed.Store]);
            Assert.Equal(new KeyValuePair<Guid, string>(seed.Store, "کیان Market"),
                Assert.Single((await api.LookupStoreNamesAsync([seed.Store, seed.Store, missing], ct)).Value));
            Assert.Equal(new KeyValuePair<Guid, string>(seed.CustomerCategory, "Retail"),
                Assert.Single(await api.GetCustomerCategoryNamesAsync([seed.CustomerCategory, seed.CustomerCategory, missing], ct)));
            Assert.Equal(new KeyValuePair<Guid, string>(seed.StoreCategory, "Default category"),
                Assert.Single(await api.GetStoreCategoryNamesAsync([seed.StoreCategory, Guid.Empty, missing], ct)));
            Assert.Equal(seed.CustomerCategory, Assert.Single(await api.GetAssignedCustomerCategoryIdsAsync(seed.Customer, ct)));
            Assert.Equal(seed.StoreCategory, Assert.Single(await api.GetAssignedStoreCategoryIdsAsync(seed.Store, ct)));
            Assert.Equal(seed.Vendor, Assert.Single(await api.GetAssignedVendorIdsForStoreAsync(seed.Store, ct)));
            Assert.Equal(seed.Branch, Assert.Single(await api.GetStoreVendorBranchIdsAsync(seed.Store, ct)));
            Assert.Equal(seed.Branch, Assert.Single((await api.LookupStoreVendorBranchIdsAsync(seed.Store, ct)).Value));
            Assert.True(await api.IsVendorAssignedToStoreAsync(seed.Store, seed.Vendor, ct));
            Assert.False(await api.IsVendorAssignedToStoreAsync(seed.SecondStore, seed.Vendor, ct));
            Assert.Equal(seed.SecondStore, Assert.Single(await api.FindNearbyActiveStoreIdsAsync(seed.Store, 2, 10, ct)));

            Assert.Empty(await api.GetCustomerNamesAsync([missing], ct));
            Assert.Empty((await api.LookupStoreNamesAsync([missing], ct)).Value);
            Assert.Empty(await api.GetAssignedCustomerCategoryIdsAsync(missing, ct));
            Assert.Empty(await api.GetAssignedStoreCategoryIdsAsync(missing, ct));
            Assert.Empty(await api.GetAssignedVendorIdsForStoreAsync(missing, ct));
            Assert.Empty(await api.GetStoreVendorBranchIdsAsync(missing, ct));
            Assert.Empty(await api.FindNearbyActiveStoreIdsAsync(missing, 2, 10, ct));

            using var cancelled = new CancellationTokenSource();
            await cancelled.CancelAsync();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => api.LookupStoreNamesAsync([seed.Store], cancelled.Token));
        });

    [Fact]
    public Task Store_access_and_checkout_facades_preserve_typed_scope_and_projection_contracts() =>
        WithQueryCoverageAsync(async (provider, seed, ct) =>
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            ICustomerStoreAccessApi access = scope.ServiceProvider.GetRequiredService<ICustomerStoreAccessApi>();
            ICustomerCheckoutApi checkout = scope.ServiceProvider.GetRequiredService<ICustomerCheckoutApi>();
            Assert.True(await access.CanAccessFinancialScopeAsync(seed.Member, seed.Customer, ct));
            Assert.False(await access.CanAccessFinancialScopeAsync(seed.Outsider, seed.Customer, ct));
            Assert.True(await access.CanAccessStoreOrderHistoryAsync(seed.Restricted, seed.Customer, seed.Store, ct));
            Assert.False(await access.CanAccessStoreOrderHistoryAsync(seed.Restricted, seed.Customer, seed.SecondStore, ct));
            Assert.Equal(seed.Branch, Assert.Single((await access.GetOrderableVendorBranchIdsAsync(
                seed.Restricted, seed.Customer, seed.Store, cancellationToken: ct)).Value));
            CustomerOrderableBranch branch = Assert.Single((await access.GetOrderableBranchesAsync(
                seed.Member, seed.Customer, seed.Store, cancellationToken: ct)).Value);
            Assert.Equal(new CustomerOrderableBranch(seed.Branch, seed.Vendor), branch);
            Assert.Equal("Customers.NotFound", (await access.GetOrderableBranchesAsync(
                seed.Restricted, seed.Customer, seed.SecondStore, cancellationToken: ct)).Error.Code);
            Assert.True((await access.EnsurePricingScopeAsync(seed.Customer, seed.Store, seed.Member, ct)).IsSuccess);
            Assert.Equal(VendorBranchAccessRequestStatus.Pending,
                (await access.LookupVendorBranchAccessRequestStatusAsync(seed.Store, seed.Customer, seed.PendingVendor, ct)).Value);
            Assert.Equal(VendorBranchAccessRequestStatus.Pending,
                await access.GetLatestVendorBranchAccessRequestStatusAsync(seed.Store, seed.Customer, seed.PendingVendor, ct));
            Assert.Null(await access.GetLatestVendorBranchAccessRequestStatusAsync(seed.Store, seed.OtherCustomer, seed.PendingVendor, ct));

            CustomerStorefrontAudienceLookup storefront = await access.GetStorefrontAudienceAsync(seed.Member, seed.Customer, seed.Store, ct);
            Assert.Equal(CustomerStorefrontAudienceStatus.Accessible, storefront.Status);
            Assert.Equal(seed.Store, storefront.Audience!.StoreId);
            Assert.Equal(CustomerStorefrontAudienceStatus.StoreNotAllowed,
                (await access.GetStorefrontAudienceAsync(seed.Member, seed.Customer, seed.ForeignStore, ct)).Status);
            Assert.Equal(CustomerStorefrontAudienceStatus.CustomerNotFound,
                (await access.GetStorefrontAudienceAsync(seed.Member, seed.ArchivedCustomer, seed.ArchivedStore, ct)).Status);

            CustomerDiscountAudienceLookup audience = await access.GetDiscountAudienceAsync(
                seed.Member, seed.Customer, seed.Store, cancellationToken: ct);
            Assert.True(audience.Succeeded);
            Assert.Equal(seed.Payment, Assert.Single(audience.Audience!.AllowedPaymentMethodIds!));
            Assert.Null((await access.GetDiscountAudienceAsync(
                seed.Outsider, seed.Customer, seed.Store, cancellationToken: ct)).Audience);

            CustomerCheckoutSnapshot snapshot = (await checkout.GetCheckoutSnapshotAsync(seed.Member, seed.Customer, seed.Store, ct)).Value;
            Assert.Equal((seed.Customer, seed.Store, "Kian Customer", "کیان Market"),
                (snapshot.CustomerId, snapshot.StoreId, snapshot.CustomerName, snapshot.StoreName));
            Assert.Equal(seed.Delivery, Assert.Single(snapshot.AllowedDeliveryMethodIds!));
            Assert.Equal("Customers.StoreAccessDenied",
                (await checkout.GetCheckoutSnapshotAsync(seed.Outsider, seed.Customer, seed.Store, ct)).Error.Code);
            Assert.Equal(seed.Store, (await checkout.WithActiveStoreAsync(
                seed.Customer, seed.Store, _ => Task.FromResult(Result.Success(seed.Store)), ct)).Value);
            Assert.True((await checkout.WithActiveStoreAsync<Guid>(
                seed.Customer, seed.ForeignStore, _ => throw new InvalidOperationException("Unexpected lease callback"), ct)).IsFailure);
        });

    [Fact]
    public Task Registration_facade_persists_one_membership_and_reports_a_conflicting_owner() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            ICustomerDirectoryApi api = scope.ServiceProvider.GetRequiredService<ICustomerDirectoryApi>();
            var user = Guid.NewGuid();
            Assert.True((await api.EnsureRegisteredCustomerAsync(user, "First", "Last", "09120000000", "0000006839", ct)).IsSuccess);
            Assert.True((await api.EnsureRegisteredCustomerAsync(user, "First", "Last", "09120000000", "0000006839", ct)).IsSuccess);
            Assert.Equal("Customers.RegistrationRequiresReview", (await api.EnsureRegisteredCustomerAsync(
                Guid.NewGuid(), "First", "Last", "09120000000", "0000006839", ct)).Error.Code);
            await VerifyCommandStateAsync(provider, async db =>
            {
                Customer customer = Assert.Single(await db.Set<Customer>().AsNoTracking().ToListAsync(ct));
                CustomerMembership membership = Assert.Single(await db.Set<CustomerMembership>().AsNoTracking().ToListAsync(ct));
                Assert.Equal((user, "First", "Last", true), (customer.Id, customer.FirstName, customer.LastName, customer.IsActive));
                Assert.Equal((user, customer.Id), (membership.UserId, membership.CustomerId));
            });
        });

    [Fact]
    public Task Import_facade_maps_all_six_entry_points_and_persists_the_exported_city_identifier()
    {
        var vendor = Guid.NewGuid();
        var branch = Guid.NewGuid();
        var pricing = new CommandVendorBranches([new VendorBranchLookup(branch, "Import branch", "BR", vendor, "Vendor")]);
        return WithDatabaseAsync(async (provider, ct) =>
        {
            QuerySeed seed = await SeedQueryCoverageAsync(provider, ct);
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            ICustomersImportApi api = scope.ServiceProvider.GetRequiredService<ICustomersImportApi>();
            Assert.Empty((await api.ImportCustomersAsync(new ImportCustomersRequest([]), ct)).Results);
            Assert.Empty((await api.ImportStoresAsync(new ImportStoresRequest([]), ct)).Results);
            Assert.Empty((await api.ImportStoreVendorBranchesAsync(new ImportStoreVendorBranchesRequest([]), ct)).Results);
            var customer = new ImportCustomersCustomerItem(Guid.NewGuid(), CustomerImportActions.Upsert, "contract-customer", "API", "Imported");
            var customerRequest = new ImportCustomersRequest([customer]);
            Assert.Equal(customer.Id, Assert.Single((await api.ApplyCustomersImportAsync(customerRequest, ct)).Value.Results).Id);
            Assert.True(Assert.Single((await api.ImportCustomersAsync(customerRequest, ct)).Results).Succeeded);

            var cityExport = new ExportCustomersMasterDataQuery("cities");
            string cityCsv = (await SendCommandAsync(provider, cityExport, ct)).Value.Content;
            string[] cityRow = cityCsv.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries)[1].Split(',');
            int cityCode = int.Parse(cityRow[0], System.Globalization.CultureInfo.InvariantCulture);
            Assert.Equal(seed.City, cityCode);
            var store = new ImportCustomersStoreItem(Guid.NewGuid(), StoreImportActions.Upsert, "contract-store",
                customer.Id, "Imported store", "IS", CityId: cityCode);
            var storeRequest = new ImportStoresRequest([store]);
            Assert.True(Assert.Single((await api.ApplyStoresImportAsync(storeRequest, ct)).Value.Results).Succeeded);
            Assert.True(Assert.Single((await api.ImportStoresAsync(storeRequest, ct)).Results).Succeeded);

            var link = new ImportCustomersStoreVendorBranchItem(Guid.NewGuid(), StoreVendorBranchImportActions.Upsert,
                "contract-map", store.Id, vendor, branch);
            var mapping = new ImportStoreVendorBranchesRequest([link]);
            Assert.True(Assert.Single((await api.ApplyStoreVendorBranchesImportAsync(mapping, ct)).Value.Results).Succeeded);
            Assert.True(Assert.Single((await api.ImportStoreVendorBranchesAsync(mapping, ct)).Results).Succeeded);
            var invalid = new ImportStoreVendorBranchesRequest([link with { Action = -1 }]);
            Result<ImportStoreVendorBranchesResponse> rejected = await api.ApplyStoreVendorBranchesImportAsync(invalid, ct);
            Assert.True(rejected.IsFailure);
            Assert.Equal(rejected.Error.Code, Assert.Single((await api.ImportStoreVendorBranchesAsync(invalid, ct)).Results).ErrorCode);

            await VerifyCommandStateAsync(provider, async db =>
            {
                Store persisted = await db.Set<Store>().AsNoTracking().SingleAsync(row => row.Id == store.Id, ct);
                StoreVendorBranch relation = await db.Set<StoreVendorBranch>().AsNoTracking().SingleAsync(row => row.Id == link.Id, ct);
                Assert.Equal(customer.Id, persisted.CustomerId);
                Assert.Equal(cityCode, persisted.CityId);
                Assert.Equal((store.Id, vendor, branch), (relation.StoreId, relation.VendorId, relation.VendorBranchId));
                Assert.Equal("Imported", (await db.Set<Customer>().AsNoTracking().SingleAsync(row => row.Id == customer.Id, ct)).Name);
            });
        }, services => services.AddSingleton<IPricingClient>(pricing), useDedicatedReadLogin: true);
    }
}
