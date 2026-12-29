using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.Customers.Application.Integrations.Ordering;
using OrderPro.Modules.Customers.Application.Integrations.Pricing;
using OrderPro.Modules.Customers.Domain.CustomerCategories;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerCategoryMemberships;
using OrderPro.Modules.Customers.Domain.Customers.CustomerCreditLedgers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerMemberships;
using OrderPro.Modules.Customers.Domain.StoreCategories;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.Stores.StoreAccessGrants;
using OrderPro.Modules.Customers.Domain.Stores.StoreCategoryMemberships;
using OrderPro.Modules.Customers.Domain.Stores.StoreVendorBranches;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Fact]
    public Task HTTP_category_writes_preserve_visibility_order_associations_and_conflict_status()
    {
        ServiceDescriptor[] registrations = [];
        return WithDatabaseAsync(async (provider, ct) =>
        {
            QuerySeed seed = await SeedQueryCoverageAsync(provider, ct);
            await using WebApplication app = await StartContractServerAsync(registrations, ct);
            using HttpClient client = app.GetTestClient();
            const string master = "customers-master-data";
            const string manage = "customers-manage";
            var actor = Guid.NewGuid();
            var customerInput = new { Name = "HTTP category", Slug = "http-category", Color = "#123456", SortOrder = 8 };
            Guid customerCategory = (await CreateViaHttpAsync(client, "customer-categories", actor, master, customerInput, ct)).GetGuid();
            using HttpResponseMessage duplicate = await SendContractAsync(client, HttpMethod.Post, "/v1/customer-categories", actor, master, ct, customerInput);
            await AssertProblemAsync(duplicate, HttpStatusCode.Conflict, "CustomerCategories.SlugAlreadyExists", ct);
            await ExpectNoContentAsync(client, HttpMethod.Put, $"/v1/customer-categories/{customerCategory:D}", actor, master,
                new { Name = "Revised", Slug = "http-category", Color = "#123456", SortOrder = 9, IsActive = true }, ct);

            Guid storeCategory = (await CreateViaHttpAsync(client, "store-categories", actor, master,
                new { Name = "HTTP store category", DiscountPercent = 20m, SortOrder = 9 }, ct)).GetGuid();
            await ExpectNoContentAsync(client, HttpMethod.Put, $"/v1/store-categories/{storeCategory:D}", actor, master,
                new { Name = "Revised store category", DiscountPercent = 30m, SortOrder = 10 }, ct);

            string customerLinks = $"/v1/customers/{seed.Customer:D}/categories";
            string storeLinks = $"/v1/stores/{seed.Store:D}/categories";
            await ExpectNoContentAsync(client, HttpMethod.Post, customerLinks, actor, manage, new { CategoryIds = new[] { customerCategory } }, ct);
            await ExpectNoContentAsync(client, HttpMethod.Post, storeLinks, actor, manage, new { CategoryIds = new[] { storeCategory } }, ct);
            await VerifyCommandStateAsync(provider, async db =>
            {
                CustomerCategory saved = await db.Set<CustomerCategory>().AsNoTracking().SingleAsync(row => row.Id == customerCategory, ct);
                StoreCategory savedStore = await db.Set<StoreCategory>().AsNoTracking().SingleAsync(row => row.Id == storeCategory, ct);
                Assert.Equal(("Revised", 9), (saved.Name, saved.SortOrder));
                Assert.Equal((30m, 10), (savedStore.DiscountPercent, savedStore.SortOrder));
                Assert.True(await db.Set<CustomerCategoryMembership>().AnyAsync(row => row.CustomerId == seed.Customer && row.CategoryId == customerCategory, ct));
                Assert.True(await db.Set<StoreCategoryMembership>().AnyAsync(row => row.StoreId == seed.Store && row.CategoryId == storeCategory, ct));
            });

            await ExpectNoContentAsync(client, HttpMethod.Delete, customerLinks + $"/{customerCategory:D}", actor, manage, null, ct);
            await ExpectNoContentAsync(client, HttpMethod.Delete, storeLinks + $"/{storeCategory:D}", actor, manage, null, ct);
            await ExpectNoContentAsync(client, HttpMethod.Delete, $"/v1/customer-categories/{customerCategory:D}", actor, master, null, ct);
            await ExpectNoContentAsync(client, HttpMethod.Delete, $"/v1/store-categories/{storeCategory:D}", actor, master, null, ct);
            await VerifyCommandStateAsync(provider, async db =>
            {
                Assert.False(await db.Set<CustomerCategory>().AnyAsync(row => row.Id == customerCategory, ct));
                Assert.False(await db.Set<CustomerCategoryMembership>().AnyAsync(row => row.CategoryId == customerCategory, ct));
                Assert.False(await db.Set<StoreCategory>().AnyAsync(row => row.Id == storeCategory, ct));
                Assert.False(await db.Set<StoreCategoryMembership>().AnyAsync(row => row.CategoryId == storeCategory, ct));
            });
        }, services =>
        {
            services.AddSingleton<IOrderingMethodsClient>(new CommandOrderingStub());
            registrations = [.. services];
        }, useDedicatedReadLogin: true);
    }

    [Fact]
    public Task HTTP_access_and_credit_commands_bind_actor_and_keep_durable_state_and_replay()
    {
        ServiceDescriptor[] registrations = [];
        return WithDatabaseAsync(async (provider, ct) =>
        {
            QuerySeed seed = await SeedQueryCoverageAsync(provider, ct);
            await using WebApplication app = await StartContractServerAsync(registrations, ct);
            using HttpClient client = app.GetTestClient();
            const string access = "customers-access";
            const string credit = "customers-credit";
            var actor = Guid.NewGuid();
            var user = Guid.NewGuid();
            var assignedUser = Guid.NewGuid();
            await ExpectNoContentAsync(client, HttpMethod.Post, "/v1/customer-memberships", actor, access,
                new { UserId = user, CustomerId = seed.Customer }, ct);
            await ExpectNoContentAsync(client, HttpMethod.Post, "/v1/store-access-grants", actor, access,
                new { UserId = user, CustomerId = seed.Customer, StoreId = seed.Store }, ct);
            await ExpectNoContentAsync(client, HttpMethod.Post, "/v1/customer-access-grants", actor, access,
                new { UserId = assignedUser, Assignments = new[] { new { CustomerId = seed.Customer, StoreIds = new[] { seed.SecondStore } } } }, ct);
            Guid membership = Guid.Empty;
            Guid storeGrant = Guid.Empty;
            await VerifyCommandStateAsync(provider, async db =>
            {
                membership = (await db.Set<CustomerMembership>().AsNoTracking().SingleAsync(row => row.UserId == user, ct)).Id;
                storeGrant = (await db.Set<StoreAccessGrant>().AsNoTracking().SingleAsync(row => row.UserId == user, ct)).Id;
                Assert.True(await db.Set<StoreAccessGrant>().AnyAsync(row => row.UserId == assignedUser && row.StoreId == seed.SecondStore, ct));
            });
            await ExpectNoContentAsync(client, HttpMethod.Delete, $"/v1/store-access-grants/{storeGrant:D}", actor, access, null, ct);
            await ExpectNoContentAsync(client, HttpMethod.Delete, $"/v1/customer-memberships/{membership:D}", actor, access, null, ct);

            string customer = $"/v1/customers/{seed.Customer:D}";
            JsonElement detail = await GetContractJsonAsync(client, customer, actor, "customers-read", ct);
            await ExpectNoContentAsync(client, HttpMethod.Post, customer + "/credit-limit", actor, credit,
                new { CreditLimit = 200m, RowVersion = detail.GetProperty("rowVersion").GetString(), IdempotencyKey = "http-limit" }, ct);
            var adjustment = new { TargetBalance = 50m, Description = "HTTP adjustment", IdempotencyKey = "http-adjustment" };
            await ExpectNoContentAsync(client, HttpMethod.Post, customer + "/credit-adjustments", actor, credit, adjustment, ct);
            await ExpectNoContentAsync(client, HttpMethod.Post, customer + "/credit-adjustments", actor, credit, adjustment, ct);
            await VerifyCommandStateAsync(provider, async db =>
            {
                Customer saved = await db.Set<Customer>().AsNoTracking().SingleAsync(row => row.Id == seed.Customer, ct);
                Assert.Equal((200m, 50m), (saved.CreditLimit, saved.CurrentCredit));
                CustomerCreditLedger ledger = await db.Set<CustomerCreditLedger>().AsNoTracking()
                    .SingleAsync(row => row.CustomerId == seed.Customer && row.CreatedByUserId == actor, ct);
                Assert.Equal(50m, ledger.BalanceAfter);
                Assert.False(await db.Set<CustomerMembership>().AnyAsync(row => row.Id == membership, ct));
                Assert.False(await db.Set<StoreAccessGrant>().AnyAsync(row => row.Id == storeGrant, ct));
            });
        }, services => registrations = [.. services], useDedicatedReadLogin: true);
    }

    [Fact]
    public Task HTTP_store_administration_enforces_concurrency_and_commits_vendor_mapping_and_activation()
    {
        ServiceDescriptor[] registrations = [];
        var vendor = Guid.NewGuid();
        var branch = Guid.NewGuid();
        var pricing = new CommandVendorBranches([new VendorBranchLookup(branch, "Branch", "B01", vendor, "Vendor")]);
        return WithDatabaseAsync(async (provider, ct) =>
        {
            QuerySeed seed = await SeedQueryCoverageAsync(provider, ct);
            await using WebApplication app = await StartContractServerAsync(registrations, ct);
            using HttpClient client = app.GetTestClient();
            const string manage = "customers-manage";
            var actor = Guid.NewGuid();
            Guid store = (await CreateViaHttpAsync(client, "stores", actor, manage,
                new { CustomerId = seed.Customer, Name = "HTTP store", Code = "HTTP-S", IdempotencyKey = "http-new-store" }, ct)).GetGuid();
            string resource = $"/v1/stores/{store:D}";
            JsonElement detail = await GetContractJsonAsync(client, resource, actor, "customers-read", ct);
            string? rowVersion = detail.GetProperty("rowVersion").GetString();
            await ExpectNoContentAsync(client, HttpMethod.Put, resource, actor, manage,
                new { Name = "HTTP revised store", RowVersion = rowVersion, IdempotencyKey = "http-edit-store" }, ct);
            using HttpResponseMessage stale = await SendContractAsync(client, HttpMethod.Put, resource, actor, manage, ct,
                new { Name = "Stale edit", RowVersion = rowVersion, IdempotencyKey = "http-stale-store" });
            await AssertProblemAsync(stale, HttpStatusCode.Conflict, StoreErrors.ConcurrencyConflict.Code, ct);

            Guid mapping = (await CreateViaHttpAsync(client, $"stores/{store:D}/vendor-branches", actor, manage,
                new { VendorId = vendor, VendorBranchId = branch, ActualBranchVendorId = vendor, IdempotencyKey = "http-vendor-mapping" }, ct)).GetGuid();
            await VerifyCommandStateAsync(provider, async db =>
            {
                StoreVendorBranch saved = await db.Set<StoreVendorBranch>().AsNoTracking().SingleAsync(row => row.Id == mapping, ct);
                Assert.Equal((store, vendor, branch), (saved.StoreId, saved.VendorId, saved.VendorBranchId));
            });
            await ExpectNoContentAsync(client, HttpMethod.Delete, resource + $"/vendor-branches/{mapping:D}", actor, manage, null, ct);
            await ExpectNoContentAsync(client, HttpMethod.Patch, resource + "/activation", actor, manage, new { IsActive = false }, ct);
            await VerifyCommandStateAsync(provider, async db =>
            {
                Store saved = await db.Set<Store>().AsNoTracking().SingleAsync(row => row.Id == store, ct);
                Assert.Equal((seed.Customer, "HTTP revised store", false), (saved.CustomerId, saved.Name, saved.IsActive));
                Assert.False(await db.Set<StoreVendorBranch>().AnyAsync(row => row.Id == mapping, ct));
            });
        }, services =>
        {
            services.AddSingleton<IPricingClient>(pricing).AddSingleton<IOrderingMethodsClient>(new CommandOrderingStub());
            registrations = [.. services];
        }, useDedicatedReadLogin: true);
    }
}
