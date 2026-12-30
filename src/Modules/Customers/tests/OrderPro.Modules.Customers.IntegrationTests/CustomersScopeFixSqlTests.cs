using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.BuildingBlocks.Application.Caching;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Fact]
    public Task HTTP_directory_and_intelligence_enforce_resource_scope_without_restricting_internal_directory_reads()
    {
        ServiceDescriptor[] registrations = [];
        VisitorStoreSession? visitor = null;
        return WithQueryCoverageAsync(async (provider, seed, ct) =>
        {
            await using AsyncServiceScope svcScope = provider.CreateAsyncScope();
            ICustomerDirectoryApi internalApi = svcScope.ServiceProvider.GetRequiredService<ICustomerDirectoryApi>();
            Assert.Equal(seed.OtherCustomer, Assert.Single(await internalApi.GetCustomerNamesAsync([seed.OtherCustomer], ct)).Key);
            Assert.Equal(seed.ForeignStore, Assert.Single(await internalApi.GetStoreNamesAsync([seed.ForeignStore], ct)).Key);

            visitor = new VisitorStoreSession(seed.Outsider, Guid.NewGuid(), Guid.NewGuid(), seed.Customer, seed.Store);
            await using WebApplication app = await StartContractServerAsync(registrations, ct);
            using HttpClient client = app.GetTestClient();
            var customerIds = new { Ids = new[] { seed.Customer, seed.OtherCustomer, seed.InactiveCustomer, seed.ArchivedCustomer } };
            var storeIds = new { Ids = new[] { seed.Store, seed.SecondStore, seed.ForeignStore, seed.ClosedStore, seed.ArchivedStore } };
            var ownerIds = new { CustomerIds = new[] { seed.Customer, seed.OtherCustomer, seed.ArchivedCustomer } };

            async Task<JsonElement> Lookup(string path, Guid subject, object input, string? permission = null, string? handle = null)
            {
                using HttpResponseMessage response = await SendContractAsync(client, HttpMethod.Post, path, subject, permission, ct, input, handle);
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                return await response.Content.ReadFromJsonAsync<JsonElement>(ct);
            }

            JsonElement customers = await Lookup("/v1/customers/by-ids", seed.Member, customerIds);
            Assert.Equal(seed.Customer, Assert.Single(customers.EnumerateArray()).GetProperty("id").GetGuid());
            JsonElement stores = await Lookup("/v1/stores/by-ids", seed.Restricted, storeIds);
            Assert.Equal(seed.Store, Assert.Single(stores.EnumerateArray()).GetProperty("id").GetGuid());
            JsonElement groups = await Lookup("/v1/stores/by-customer-ids", seed.Restricted, ownerIds);
            JsonElement owner = Assert.Single(groups.EnumerateArray());
            Assert.Equal(seed.Customer, owner.GetProperty("customerId").GetGuid());
            Assert.Equal(seed.Store, Assert.Single(owner.GetProperty("stores").EnumerateArray()).GetProperty("id").GetGuid());
            Assert.Empty((await Lookup("/v1/stores/by-ids", Guid.NewGuid(), storeIds)).EnumerateArray());

            var directoryReader = Guid.NewGuid();
            Assert.Equal(4, (await Lookup("/v1/customers/by-ids", directoryReader, customerIds, "customers-read")).GetArrayLength());
            Assert.Equal(5, (await Lookup("/v1/stores/by-ids", directoryReader, storeIds, "customers-read")).GetArrayLength());
            Assert.Equal(3, (await Lookup("/v1/stores/by-customer-ids", directoryReader, ownerIds, "customers-read")).GetArrayLength());

            foreach (string route in new[] { "/v1/intelligence/customers", $"/v1/intelligence/customers/{seed.OtherCustomer:D}",
                         "/v1/intelligence/stores", $"/v1/intelligence/stores/{seed.ForeignStore:D}" })
            {
                using HttpResponseMessage forbidden = await SendContractAsync(client, HttpMethod.Get, route, seed.Member, null, ct);
                Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
                JsonElement projection = await GetContractJsonAsync(client, route, directoryReader, "customers-read", ct);
                Assert.True(projection.ValueKind is JsonValueKind.Array or JsonValueKind.Object);
            }

            const string handle = "contract-visitor";
            ICacheService cache = app.Services.GetRequiredService<ICacheService>();
            await cache.SetAsync(VisitorStoreSessionContract.CacheKey(handle), visitor, cancellationToken: ct);
            JsonElement delegated = await Lookup("/v1/stores/by-ids", seed.Outsider, storeIds, "customers-read", handle);
            Assert.Equal(seed.Store, Assert.Single(delegated.EnumerateArray()).GetProperty("id").GetGuid());
            JsonElement delegatedCustomer = await Lookup("/v1/customers/by-ids", seed.Outsider, customerIds, "customers-read", handle);
            Assert.Equal(seed.Customer, Assert.Single(delegatedCustomer.EnumerateArray()).GetProperty("id").GetGuid());
            using HttpResponseMessage scopedReport = await SendContractAsync(client, HttpMethod.Get, "/v1/intelligence/customers",
                seed.Outsider, "customers-read", ct, visitorHandle: handle);
            await AssertProblemAsync(scopedReport, HttpStatusCode.Forbidden, "Customers.StoreAccessDenied", ct);

            await cache.RemoveAsync(VisitorStoreSessionContract.CacheKey(handle), ct);
            using HttpResponseMessage stale = await SendContractAsync(client, HttpMethod.Post, "/v1/stores/by-ids",
                seed.Outsider, "customers-read", ct, storeIds, handle);
            await AssertProblemAsync(stale, HttpStatusCode.Forbidden, "Customers.StoreAccessDenied", ct);
        }, services =>
        {
            services.AddSingleton(_ => visitor!);
            registrations = [.. services];
        });
    }

    [Fact]
    public Task HTTP_rejects_out_of_scope_vendor_requests_and_empty_optional_owners_without_SQL_changes()
    {
        ServiceDescriptor[] registrations = [];
        var vendor = Guid.NewGuid();
        IPricingQueryApi pricing = DispatchProxy.Create<IPricingQueryApi, StoreRegistrationSqlTests.PricingStub>();
        ((StoreRegistrationSqlTests.PricingStub)pricing).Vendors = [new(vendor, "VENDOR", "Vendor", true)];
        return WithQueryCoverageAsync(async (_, seed, ct) =>
        {
            await using WebApplication app = await StartContractServerAsync(registrations, ct);
            using HttpClient client = app.GetTestClient();
            const string profile = "customer-profile:read";
            static string VendorPath(Guid customerId, Guid storeId) =>
                $"/v1/customers/{customerId:D}/stores/{storeId:D}/vendor-branch-access-requests";

            var input = new { VendorId = vendor };
            using HttpResponseMessage outsider = await SendContractAsync(client, HttpMethod.Post,
                VendorPath(seed.Customer, seed.Store), seed.Outsider, profile, ct, input);
            await AssertProblemAsync(outsider, HttpStatusCode.NotFound, "Stores.CustomerNotFound", ct);
            using HttpResponseMessage restricted = await SendContractAsync(client, HttpMethod.Post,
                VendorPath(seed.Customer, seed.SecondStore), seed.Restricted, profile, ct, input);
            await AssertProblemAsync(restricted, HttpStatusCode.NotFound, "Stores.NotFound", ct);
            using HttpResponseMessage inactive = await SendContractAsync(client, HttpMethod.Post,
                VendorPath(seed.Customer, seed.ClosedStore), seed.Member, profile, ct, input);
            await AssertProblemAsync(inactive, HttpStatusCode.NotFound, "Stores.NotFound", ct);
            using HttpResponseMessage archived = await SendContractAsync(client, HttpMethod.Post,
                VendorPath(seed.ArchivedCustomer, seed.ArchivedStore), seed.Member, profile, ct, input);
            await AssertProblemAsync(archived, HttpStatusCode.NotFound, "Stores.CustomerNotFound", ct);
            using HttpResponseMessage foreignStore = await SendContractAsync(client, HttpMethod.Post,
                VendorPath(seed.Customer, seed.ForeignStore), seed.Member, profile, ct, input);
            await AssertProblemAsync(foreignStore, HttpStatusCode.NotFound, "Stores.NotFound", ct);
            using HttpResponseMessage invalidVisitor = await SendContractAsync(client, HttpMethod.Post,
                VendorPath(seed.Customer, seed.Store), seed.Member, profile, ct, input, "invalid-visitor");
            await AssertProblemAsync(invalidVisitor, HttpStatusCode.Forbidden, "Customers.StoreAccessDenied", ct);

            string store = $"/v1/stores/{seed.Store:D}";
            JsonElement detail = await GetContractJsonAsync(client, store, seed.Member, "customers-read", ct);
            using HttpResponseMessage emptyOwner = await SendContractAsync(client, HttpMethod.Put,
                store, seed.Member, "customers-manage", ct, new
                {
                    CustomerId = Guid.Empty,
                    Name = "Rejected owner",
                    RowVersion = detail.GetProperty("rowVersion").GetString(),
                    IdempotencyKey = "empty-owner"
                });
            Assert.Equal(HttpStatusCode.BadRequest, emptyOwner.StatusCode);
            JsonElement validation = await emptyOwner.Content.ReadFromJsonAsync<JsonElement>(ct);
            Assert.Contains(validation.GetProperty("errors").EnumerateArray(), error => error.GetProperty("code").GetString() == "NotEmptyValidator");
        }, services =>
        {
            services.AddSingleton(pricing);
            services.AddSingleton<IPricingVendorDirectoryApi>((StoreRegistrationSqlTests.PricingStub)pricing);
            registrations = [.. services];
        });
    }
}
