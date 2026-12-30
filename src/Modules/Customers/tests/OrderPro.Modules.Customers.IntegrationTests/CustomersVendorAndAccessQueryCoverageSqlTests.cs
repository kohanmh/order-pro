using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Customers.Application.Customers.Queries.Access;
using OrderPro.Modules.Customers.Application.Customers.Queries.CanAccessFinancialScope;
using OrderPro.Modules.Customers.Application.Customers.Queries.CanAccessStoreOrderHistory;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetAccessibleStores;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetDiscountAudience;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetMyStores;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetOrderableBranches;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetStoreAccessGrants;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetAdminStoreVendorBranches;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetAssignedVendorIdsForStore;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreVendorBranchIds;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreVendorBranches;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreVendors;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreVendorsWithActivation;
using OrderPro.Modules.Customers.Application.Stores.Queries.IsVendorAssignedToStore;
using OrderPro.Modules.Customers.Application.VendorBranchAccessRequests.Queries.GetLatestVendorBranchAccessRequestStatus;
using OrderPro.Modules.Customers.Application.VendorBranchAccessRequests.Queries.GetVendorBranchAccessRequests;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.VendorBranchAccessRequests;
using OrderPro.Modules.Pricing.PublicApi;
using ICustomerDirectoryApi = OrderPro.Modules.Customers.PublicApi.ICustomerDirectoryApi;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Fact]
    public Task Authorized_query_handlers_resolve_current_membership_grants_and_discount_restrictions() =>
        WithQueryCoverageAsync(async (provider, seed, ct) =>
        {
            Assert.True((await SendCommandAsync(provider, new CanAccessFinancialScopeQuery(seed.Member, seed.Customer), ct)).Value);
            Assert.False((await SendCommandAsync(provider, new CanAccessFinancialScopeQuery(seed.Outsider, seed.Customer), ct)).Value);
            Assert.True((await SendCommandAsync(provider,
                new CanAccessStoreOrderHistoryQuery(seed.Restricted, seed.Customer, seed.Store), ct)).Value);
            Assert.False((await SendCommandAsync(provider,
                new CanAccessStoreOrderHistoryQuery(seed.Restricted, seed.Customer, seed.SecondStore), ct)).Value);
            Assert.False((await SendCommandAsync(provider,
                new CanAccessStoreOrderHistoryQuery(seed.Member, seed.Customer, seed.ForeignStore), ct)).Value);
            Assert.Equal(CustomerErrors.NotFound(seed.ArchivedCustomer), (await SendCommandAsync(provider,
                new ValidateActiveResourceScopeQuery(seed.ArchivedCustomer, seed.ArchivedStore), ct)).Error);
            Assert.False((await SendCommandAsync(provider,
                new ValidateActiveResourceScopeQuery(seed.InactiveCustomer, null), ct)).Value);
            Assert.True((await SendCommandAsync(provider, new ValidateActiveResourceScopeQuery(seed.Customer, seed.Store), ct)).Value);

            var checks = new CheckStoreAccessQuery(seed.Member, seed.Customer, seed.Store);
            Assert.True((await SendCommandAsync(provider, checks, ct)).Value);
            Assert.True((await SendCommandAsync(provider, checks with { UserId = seed.Outsider }, ct)).IsFailure);
            Assert.True((await SendCommandAsync(provider, checks with { StoreId = seed.ForeignStore }, ct)).IsFailure);
            Assert.True((await SendCommandAsync(provider, checks with { StoreId = seed.ClosedStore }, ct)).IsFailure);
            Assert.Equal(seed.Store, Assert.Single((await SendCommandAsync(provider,
                new GetAccessibleStoresQuery(seed.Restricted, seed.Customer), ct)).Value).Id);
            Assert.True((await SendCommandAsync(provider, new GetAccessibleStoresQuery(seed.Outsider, seed.Customer), ct)).IsFailure);

            StoreAccessGrantsResponse grants = (await SendCommandAsync(provider, new GetStoreAccessGrantsQuery(seed.Restricted), ct)).Value;
            Assert.Equal(seed.Customer, Assert.Single(grants.Customers).CustomerId);
            Assert.Equal(seed.Store, Assert.Single(grants.Stores).StoreId);
            Assert.True((await SendCommandAsync(provider,
                new EnsureCurrentPricingScopeQuery(seed.Restricted, seed.Customer, seed.Store), ct)).Value);
            Assert.True((await SendCommandAsync(provider,
                new EnsureCurrentPricingScopeQuery(seed.Restricted, seed.Customer, seed.SecondStore), ct)).IsFailure);
            Assert.Equal(seed.Store, (await SendCommandAsync(provider,
                new GetCurrentStorefrontQuery(seed.Member, seed.Customer, seed.Store), ct)).Value.StoreId);
            Assert.True((await SendCommandAsync(provider,
                new GetCurrentStorefrontQuery(seed.Outsider, seed.Customer, seed.Store), ct)).IsFailure);

            Assert.True((await SendCommandAsync(provider, new GetDiscountCategoriesQuery(seed.Member, seed.Customer, seed.Store), ct)).IsSuccess);
            var audience = new GetDiscountAudienceQuery(seed.Member, seed.Customer, seed.Store);
            DiscountAudienceResponse discounts = (await SendCommandAsync(provider, audience, ct)).Value;
            Assert.Equal(seed.StoreCategory, Assert.Single(discounts.StoreCategoryIds));
            Assert.Contains(seed.CustomerCategory, discounts.CustomerCategoryIds);
            Assert.Equal(seed.Payment, Assert.Single(discounts.AllowedPaymentMethodIds!));
            Assert.Equal(seed.Delivery, Assert.Single(discounts.AllowedDeliveryMethodIds!));
            Assert.True((await SendCommandAsync(provider, audience with { StoreId = seed.ForeignStore }, ct)).IsFailure);

            var orderable = new GetOrderableBranchesQuery(seed.Restricted, seed.Customer, seed.Store);
            Assert.Equal(seed.Branch, Assert.Single((await SendCommandAsync(provider, orderable, ct)).Value.VendorBranchIds));
            Assert.True((await SendCommandAsync(provider, orderable with { StoreId = seed.SecondStore }, ct)).IsFailure);
        });

    [Fact]
    public Task Administrative_id_search_uses_directory_contract_and_scoped_SQL_filters() =>
        WithQueryCoverageAsync(async (provider, seed, ct) =>
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            ICustomerDirectoryApi directory = scope.ServiceProvider.GetRequiredService<ICustomerDirectoryApi>();
            Assert.Equal(seed.OtherCustomer, Assert.Single(await directory.SearchCustomerIdsAsync("  other  ", ct)));
            Assert.Equal(seed.Store, Assert.Single(await directory.SearchStoreIdsAsync(seed.Store.ToString("D"), ct)));
            Assert.Empty(await directory.SearchStoreIdsAsync("  ", ct));

            var command = new OrderPro.Modules.Customers.Application.Customers.Queries.GetAccessibleStores.GetAccessibleStoresQuery(
                seed.Restricted, seed.Customer, SearchTerm: "Foreign");
            Assert.Empty((await SendCommandAsync(provider, command, ct)).Value);
            Assert.Equal(seed.Store, Assert.Single((await SendCommandAsync(provider,
                command with { SearchTerm = "Market" }, ct)).Value).Id);
        });

    [Fact]
    public Task Vendor_query_handlers_join_sql_links_with_the_catalog_and_keep_store_scope()
    {
        IPricingQueryApi pricing = DispatchProxy.Create<IPricingQueryApi, StoreRegistrationSqlTests.PricingStub>();
        var context = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity("fixture")) };
        return WithQueryCoverageAsync(async (provider, seed, ct) =>
        {
            var fixture = (StoreRegistrationSqlTests.PricingStub)pricing;
            fixture.Branch = new(seed.Branch, "Branch", "B01", seed.Vendor, "Vendor", true);
            fixture.Vendors = [new(seed.PendingVendor, "PEND", "Pending vendor", true)];
            provider.GetRequiredService<IHttpContextAccessor>().HttpContext = context;

            Assert.Equal(seed.Vendor, Assert.Single((await SendCommandAsync(provider, new GetAssignedVendorIdsForStoreQuery(seed.Store), ct)).Value));
            Assert.Equal(seed.Branch, Assert.Single((await SendCommandAsync(provider, new GetStoreVendorBranchIdsQuery(seed.Store), ct)).Value));
            Assert.Empty((await SendCommandAsync(provider, new GetStoreVendorBranchIdsQuery(seed.SecondStore), ct)).Value);
            Assert.True((await SendCommandAsync(provider, new IsVendorAssignedToStoreQuery(seed.Store, seed.Vendor), ct)).Value);
            Assert.False((await SendCommandAsync(provider, new IsVendorAssignedToStoreQuery(seed.SecondStore, seed.Vendor), ct)).Value);

            StoreVendorBranchResponse detail = Assert.Single((await SendCommandAsync(provider, new GetStoreVendorBranchesQuery(seed.Store), ct)).Value);
            Assert.Equal((seed.Mapping, seed.Branch, "B01"), (detail.Id, detail.VendorBranchId, detail.VendorBranchCode));
            Assert.Empty((await SendCommandAsync(provider, new GetStoreVendorBranchesQuery(seed.SecondStore), ct)).Value);
            Assert.True((await SendCommandAsync(provider, new GetStoreVendorBranchesQuery(Guid.NewGuid()), ct)).IsFailure);
            IReadOnlyList<StoreVendorWithActivationResponse> vendors = (await SendCommandAsync(provider, new GetStoreVendorsWithActivationQuery(seed.Store), ct)).Value;
            Assert.True(Assert.Single(vendors, item => item.Id == seed.Vendor).ActiveForStore);
            Assert.False(Assert.Single(vendors, item => item.Id == seed.PendingVendor).ActiveForStore);
            PaginatedResult<StoreVendorResponse> page = (await SendCommandAsync(provider, new GetStoreVendorsQuery(1, 10, seed.Store, seed.Vendor), ct)).Value;
            Assert.Equal(1, page.TotalCount);
            Assert.Equal(seed.Vendor, Assert.Single(page.Items).VendorId);
            Assert.Equal(("Vendor", "Branch"), (page.Items[0].VendorName, page.Items[0].VendorBranchName));
            PaginatedResult<AdminStoreVendorBranchResponse> mappings = (await SendCommandAsync(provider,
                new GetAdminStoreVendorBranchesQuery(1, 10, "Market", seed.Store, seed.Vendor), ct)).Value;
            Assert.Equal(1, mappings.TotalCount);
            Assert.Equal(seed.Customer, Assert.Single(mappings.Items).CustomerId);

            var mine = new GetMyStoresQuery(seed.Restricted, seed.Customer);
            MyStoreResponse store = Assert.Single((await SendCommandAsync(provider, mine, ct)).Value);
            Assert.Equal(seed.Store, store.Id);
            Assert.Equal(seed.Branch, Assert.Single(store.CurrentBranches).Id);
            Assert.Empty((await SendCommandAsync(provider, mine with { UserId = seed.Outsider }, ct)).Value);

            var requests = new GetVendorBranchAccessRequestsQuery(1, 10, VendorBranchAccessRequestStatus.Pending, "TAG1", "PEND", "كيان Market");
            VendorBranchAccessRequestItem item = Assert.Single((await SendCommandAsync(provider, requests, ct)).Value.Items);
            Assert.Equal((seed.Request, "Pending vendor", "TAG1"), (item.Id, item.VendorName, item.TagCode));
            Assert.Equal(item, Assert.Single((await SendCommandAsync(provider, requests with { StoreName = "کیان Market" }, ct)).Value.Items));
            Assert.Empty((await SendCommandAsync(provider, requests with { Status = VendorBranchAccessRequestStatus.Approved }, ct)).Value.Items);
            Assert.Equal(VendorBranchAccessRequestStatus.Pending, (await SendCommandAsync(provider,
                new GetLatestVendorBranchAccessRequestStatusQuery(seed.Store, seed.Customer, seed.PendingVendor), ct)).Value);
            Assert.Null((await SendCommandAsync(provider,
                new GetLatestVendorBranchAccessRequestStatusQuery(seed.Store, seed.OtherCustomer, seed.PendingVendor), ct)).Value);
        }, services => services.AddSingleton(pricing)
            .AddSingleton<IPricingVendorDirectoryApi>((StoreRegistrationSqlTests.PricingStub)pricing));
    }

}
