using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Fact]
    public Task HTTP_directory_and_profile_lookups_serialize_SQL_rows_and_bind_query_filters()
    {
        ServiceDescriptor[] registrations = [];
        IPricingQueryApi pricing = DispatchProxy.Create<IPricingQueryApi, StoreRegistrationSqlTests.PricingStub>();
        return WithQueryCoverageAsync(async (provider, seed, ct) =>
        {
            var priceFixture = (StoreRegistrationSqlTests.PricingStub)pricing;
            priceFixture.Branch = new(seed.Branch, "Branch", "B01", seed.Vendor, "Vendor", true);
            priceFixture.Vendors = [new(seed.PendingVendor, "PEND", "Pending vendor", true)];
            await using WebApplication app = await StartContractServerAsync(registrations, ct);
            using HttpClient client = app.GetTestClient();
            const string read = "customers-read";
            const string profile = "customer-profile:read";
            const string master = "customers-master-data";
            const string geography = "customers-geography";
            const string credit = "customers-credit";
            const string access = "customers-access";

            (string Path, string? Permission, string? Collection, string Field, Guid Id)[] directories =
            [
                ("/v1/customers?page=1&pageSize=10&searchTerm=Kian", read, "items", "id", seed.Customer),
                ($"/v1/customers/{seed.Customer:D}", read, null, "id", seed.Customer),
                ($"/v1/customers/{seed.Customer:D}/stores", read, "", "id", seed.Store),
                ($"/v1/customers/{seed.Customer:D}/categories", profile, "", "id", seed.CustomerCategory),
                ($"/v1/stores?customerId={seed.Customer:D}&searchTerm=Market", read, "items", "id", seed.Store),
                ("/v1/stores/options", null, "", "id", seed.Store),
                ($"/v1/stores/{seed.Store:D}", read, null, "id", seed.Store),
                ($"/v1/stores/{seed.Store:D}/categories", profile, "", "id", seed.StoreCategory),
                ("/v1/customer-categories?page=1&pageSize=10", master, "items", "id", seed.CustomerCategory),
                ("/v1/customer-categories/all?onlyActive=true", master, "", "id", seed.CustomerCategory),
                ($"/v1/customer-categories/{seed.CustomerCategory:D}", master, null, "id", seed.CustomerCategory),
                ("/v1/store-categories?page=1&pageSize=10", master, "items", "id", seed.StoreCategory),
                ("/v1/store-categories/all?q=Default", master, "items", "id", seed.StoreCategory),
                ($"/v1/store-categories/{seed.StoreCategory:D}", master, null, "id", seed.StoreCategory),
                ("/v1/me/customers", profile, "", "id", seed.Customer),
                ($"/v1/me/customers/{seed.Customer:D}/stores", profile, "", "id", seed.Store),
                ("/v1/intelligence/customers", read, "", "id", seed.Customer),
                ($"/v1/intelligence/customers/{seed.Customer:D}", read, null, "id", seed.Customer),
                ($"/v1/intelligence/stores?customerId={seed.Customer:D}", read, "", "id", seed.Store),
                ($"/v1/intelligence/stores/{seed.Store:D}", read, null, "id", seed.Store),
                ($"/v1/customers/{seed.Customer:D}/credit-ledger?page=1&pageSize=10", credit, "items", "customerId", seed.Customer),
                ($"/v1/customers/credit-ledger?page=1&pageSize=10&customerId={seed.Customer:D}", credit, "items", "customerId", seed.Customer),
                ($"/v1/store-access-grants?userId={seed.Restricted:D}", access, "stores", "storeId", seed.Store),
                ($"/v1/customers/admin/store-vendor-branches?page=1&pageSize=10&storeId={seed.Store:D}", read, "items", "storeId", seed.Store),
                ($"/v1/stores/{seed.Store:D}/vendor-branches", read, "", "vendorBranchId", seed.Branch),
                ($"/v1/stores/{seed.Store:D}/vendors", profile, "", "id", seed.Vendor),
                ($"/v1/stores/vendors?page=1&pageSize=10&storeId={seed.Store:D}", read, "items", "vendorId", seed.Vendor),
                ($"/v1/me/customers/{seed.Customer:D}/my-stores", profile, "", "id", seed.Store),
                ("/v1/customers/admin/vendor-branch-access-requests?page=1&pageSize=10", read, "items", "id", seed.Request)
            ];
            foreach ((string path, string? permission, string? collection, string field, Guid id) in directories)
            {
                JsonElement body = await GetContractJsonAsync(client, path, seed.Member, permission, ct);
                if (collection is null)
                {
                    Assert.True(body.TryGetProperty(field, out JsonElement value), path);
                    Assert.Equal(id, value.GetGuid());
                }
                else
                {
                    JsonElement rows = collection.Length == 0 ? body : body.GetProperty(collection);
                    Assert.True(rows.EnumerateArray().Any(row => row.TryGetProperty(field, out JsonElement value) && value.GetGuid() == id), path);
                }

                Assert.False(body.ValueKind == JsonValueKind.Object && body.TryGetProperty("isSuccess", out _), path);
            }

            (string Path, string Permission, int Id)[] geographyLookups =
            [
                ("/v1/countries?page=1&pageSize=10&searchTerm=IRN", geography, seed.Country),
                ($"/v1/provinces?page=1&pageSize=10&countryId={seed.Country}", geography, seed.Province),
                ($"/v1/cities?page=1&pageSize=10&provinceId={seed.Province}", geography, seed.City),
                ("/v1/me/stores/cities?search=City", profile, seed.City)
            ];
            foreach ((string path, string permission, int id) in geographyLookups)
            {
                JsonElement page = await GetContractJsonAsync(client, path, seed.Member, permission, ct);
                Assert.Equal(id, Assert.Single(page.GetProperty("items").EnumerateArray()).GetProperty("id").GetInt32());
            }

            JsonElement branches = await GetContractJsonAsync(client,
                $"/v1/customers/{seed.Customer:D}/stores/{seed.Store:D}/orderable-branches", seed.Member, profile, ct);
            Assert.Equal(seed.Branch, Assert.Single(branches.GetProperty("vendorBranchIds").EnumerateArray()).GetGuid());
            JsonElement audience = await GetContractJsonAsync(client,
                $"/v1/customers/{seed.Customer:D}/discount-audience?storeId={seed.Store:D}", seed.Member, profile, ct);
            Assert.Equal(seed.Store, audience.GetProperty("storeId").GetGuid());
            JsonElement capabilities = await GetContractJsonAsync(client, "/v1/customers/capabilities", seed.Member, null, ct);
            Assert.Contains(capabilities.GetProperty("capabilities").EnumerateArray(), item => item.GetString() == "credit-profile");
            using HttpResponseMessage financial = await SendContractAsync(client, HttpMethod.Get,
                $"/v1/me/customers/{seed.Customer:D}/financial-access", seed.Member, profile, ct);
            Assert.Equal(HttpStatusCode.NoContent, financial.StatusCode);
            using HttpResponseMessage foreign = await SendContractAsync(client, HttpMethod.Get,
                $"/v1/me/customers/{seed.Customer:D}/financial-access", seed.Outsider, profile, ct);
            Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        }, services =>
        {
            services.AddSingleton(pricing);
            services.AddSingleton<IPricingVendorDirectoryApi>((StoreRegistrationSqlTests.PricingStub)pricing);
            registrations = [.. services];
        });
    }

    [Fact]
    public Task HTTP_collection_requests_bind_JSON_and_match_their_SQL_projection()
    {
        ServiceDescriptor[] registrations = [];
        return WithQueryCoverageAsync(async (_, seed, ct) =>
        {
            await using WebApplication app = await StartContractServerAsync(registrations, ct);
            using HttpClient client = app.GetTestClient();
            const string master = "customers-master-data";
            (string Path, string? Permission, object Input, string Field, Guid Id)[] lookups =
            [
                ("/v1/customers/by-ids", null, new { Ids = new[] { seed.Customer, seed.Customer } }, "id", seed.Customer),
                ("/v1/stores/by-ids", null, new { Ids = new[] { seed.Store } }, "id", seed.Store),
                ("/v1/stores/by-customer-ids", null, new { CustomerIds = new[] { seed.Customer } }, "customerId", seed.Customer),
                ("/v1/customer-categories/by-ids", master, new { Ids = new[] { seed.CustomerCategory } }, "id", seed.CustomerCategory),
                ("/v1/store-categories/by-ids", master, new { Ids = new[] { seed.StoreCategory } }, "id", seed.StoreCategory)
            ];
            foreach ((string path, string? permission, object input, string field, Guid id) in lookups)
            {
                using HttpResponseMessage response = await SendContractAsync(client, HttpMethod.Post, path, seed.Member, permission, ct, input);
                Assert.True(response.StatusCode == HttpStatusCode.OK, $"{path}: {response.StatusCode}");
                JsonElement body = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
                Assert.Equal(id, Assert.Single(body.EnumerateArray()).GetProperty(field).GetGuid());
            }

            var campaign = new { CustomerCategoryIds = new[] { seed.CustomerCategory }, StoreCategoryIds = new[] { seed.StoreCategory } };
            using HttpResponseMessage validation = await SendContractAsync(client, HttpMethod.Post,
                "/v1/campaign-category-validation", seed.Member, null, ct, campaign);
            Assert.Equal(HttpStatusCode.OK, validation.StatusCode);
            Assert.True((await validation.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("isValid").GetBoolean());
            using HttpResponseMessage resolution = await SendContractAsync(client, HttpMethod.Post,
                "/v1/campaign-users", seed.Member, null, ct, campaign);
            Assert.Equal(HttpStatusCode.OK, resolution.StatusCode);
            JsonElement targets = await resolution.Content.ReadFromJsonAsync<JsonElement>(ct);
            Assert.Equal(new[] { seed.Member, seed.Restricted }.Order(),
                targets.GetProperty("userIds").EnumerateArray().Select(id => id.GetGuid()).Order());
        }, services => registrations = [.. services]);
    }
}
