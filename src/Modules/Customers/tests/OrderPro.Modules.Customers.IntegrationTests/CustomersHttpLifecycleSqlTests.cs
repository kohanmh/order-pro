using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.Customers.Domain.Countries;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Provinces;
using OrderPro.Modules.Customers.Domain.Provinces.Cities;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Fact]
    public Task HTTP_geography_lifecycle_preserves_created_locations_FK_conflicts_and_delete_responses()
    {
        ServiceDescriptor[] registrations = [];
        return WithDatabaseAsync(async (provider, ct) =>
        {
            await using WebApplication app = await StartContractServerAsync(registrations, ct);
            using HttpClient client = app.GetTestClient();
            var actor = Guid.NewGuid();
            const string permission = "customers-geography";
            JsonElement country = await CreateViaHttpAsync(client, "countries", actor, permission,
                new { Name = "Country", Code = "CT" }, ct);
            int countryId = country.GetInt32();
            JsonElement province = await CreateViaHttpAsync(client, "provinces", actor, permission,
                new { CountryId = countryId, Name = "Province", Code = "PR" }, ct);
            int provinceId = province.GetInt32();
            JsonElement city = await CreateViaHttpAsync(client, "cities", actor, permission,
                new { ProvinceId = provinceId, Name = "City" }, ct);
            int cityId = city.GetInt32();

            await ExpectNoContentAsync(client, HttpMethod.Put, $"/v1/countries/{countryId}", actor, permission,
                new { Name = "Revised country", Code = "CT" }, ct);
            await ExpectNoContentAsync(client, HttpMethod.Put, $"/v1/provinces/{provinceId}", actor, permission,
                new { CountryId = countryId, Name = "Revised province", Code = "PR" }, ct);
            await ExpectNoContentAsync(client, HttpMethod.Put, $"/v1/cities/{cityId}", actor, permission,
                new { ProvinceId = provinceId, Name = "Revised city" }, ct);
            await VerifyCommandStateAsync(provider, async db =>
            {
                Country savedCountry = await db.Set<Country>().AsNoTracking().SingleAsync(ct);
                Province savedProvince = await db.Set<Province>().AsNoTracking().SingleAsync(ct);
                City savedCity = await db.Set<City>().AsNoTracking().SingleAsync(ct);
                Assert.Equal((countryId, "Revised country"), (savedCountry.Id, savedCountry.Name));
                Assert.Equal((provinceId, countryId, "Revised province"), (savedProvince.Id, savedProvince.CountryId, savedProvince.Name));
                Assert.Equal((cityId, provinceId, "Revised city"), (savedCity.Id, savedCity.ProvinceId, savedCity.Name));
            });

            using HttpResponseMessage inUse = await SendContractAsync(client, HttpMethod.Delete,
                $"/v1/countries/{countryId}", actor, permission, ct);
            await AssertProblemAsync(inUse, HttpStatusCode.Conflict, "Countries.HasAssociatedProvinces", ct);
            await ExpectNoContentAsync(client, HttpMethod.Delete, $"/v1/cities/{cityId}", actor, permission, null, ct);
            await ExpectNoContentAsync(client, HttpMethod.Delete, $"/v1/provinces/{provinceId}", actor, permission, null, ct);
            await ExpectNoContentAsync(client, HttpMethod.Delete, $"/v1/countries/{countryId}", actor, permission, null, ct);
            using HttpResponseMessage missing = await SendContractAsync(client, HttpMethod.Delete, $"/v1/cities/{cityId}", actor, permission, ct);
            await AssertProblemAsync(missing, HttpStatusCode.NotFound, "Cities.NotFound", ct);
            await VerifyCommandStateAsync(provider, async db =>
            {
                Assert.False(await db.Set<City>().AnyAsync(ct));
                Assert.False(await db.Set<Province>().AnyAsync(ct));
                Assert.False(await db.Set<Country>().AnyAsync(ct));
            });
        }, services => registrations = [.. services], useDedicatedReadLogin: true);
    }

    [Fact]
    public Task HTTP_customer_lifecycle_keeps_idempotency_RowVersion_and_archive_response_contracts()
    {
        ServiceDescriptor[] registrations = [];
        return WithDatabaseAsync(async (provider, ct) =>
        {
            await using WebApplication app = await StartContractServerAsync(registrations, ct);
            using HttpClient client = app.GetTestClient();
            var actor = Guid.NewGuid();
            const string manage = "customers-manage";
            const string read = "customers-read";
            var input = new { Name = "Created customer", Code = "HTTP", IdempotencyKey = "test-http-create", OutSourceID = "", OutSourceStatusID = "" };
            Guid customer = (await CreateViaHttpAsync(client, "customers", actor, manage, input, ct)).GetGuid();
            Assert.Equal(customer, (await CreateViaHttpAsync(client, "customers", actor, manage, input, ct)).GetGuid());

            string resource = $"/v1/customers/{customer:D}";
            JsonElement detail = await GetContractJsonAsync(client, resource, actor, read, ct);
            string? rowVersion = detail.GetProperty("rowVersion").GetString();
            Assert.Equal(8, Convert.FromBase64String(Assert.IsType<string>(rowVersion)).Length);
            var update = new { Name = "Revised customer", RowVersion = rowVersion, IdempotencyKey = "test-http-edit" };
            await ExpectNoContentAsync(client, HttpMethod.Put, resource, actor, manage, update, ct);
            using HttpResponseMessage stale = await SendContractAsync(client, HttpMethod.Put, resource, actor, manage, ct,
                new { Name = "Stale edit", RowVersion = rowVersion, IdempotencyKey = "test-http-stale" });
            await AssertProblemAsync(stale, HttpStatusCode.Conflict, CustomerErrors.ConcurrencyConflict.Code, ct);
            await ExpectNoContentAsync(client, HttpMethod.Delete, resource + "?reason=fixture", actor, manage, null, ct);
            await VerifyCommandStateAsync(provider, async db =>
            {
                Customer stored = await db.Set<Customer>().IgnoreQueryFilters().AsNoTracking().SingleAsync(ct);
                Assert.Equal((customer, "Revised customer", true, actor, "fixture"),
                    (stored.Id, stored.Name, stored.IsDeleted, stored.DeletedByUserId, stored.DeleteReason));
            });

            JsonElement archived = await GetContractJsonAsync(client, resource, actor, read, ct);
            Assert.Equal(customer, archived.GetProperty("id").GetGuid());
            Assert.False(archived.GetProperty("isActive").GetBoolean());
            JsonElement activeSearch = await GetContractJsonAsync(client, "/v1/customers/search?q=HTTP", actor, read, ct);
            Assert.Empty(activeSearch.GetProperty("items").EnumerateArray());
            await ExpectNoContentAsync(client, HttpMethod.Post, resource + "/restore", actor, manage, null, ct);
            await VerifyCommandStateAsync(provider, async db =>
            {
                Customer stored = await db.Set<Customer>().AsNoTracking().SingleAsync(ct);
                Assert.Equal(customer, stored.Id);
                Assert.True(stored.IsActive);
                Assert.False(stored.IsDeleted);
                Assert.Null(stored.DeletedByUserId);
            });
        }, services => registrations = [.. services], useDedicatedReadLogin: true);
    }

    private static async Task<JsonElement> CreateViaHttpAsync(
        HttpClient client, string path, Guid actor, string permission, object input, CancellationToken ct)
    {
        using HttpResponseMessage response = await SendContractAsync(client, HttpMethod.Post, "/v1/" + path, actor, permission, ct, input);
        Assert.True(response.StatusCode == HttpStatusCode.Created, $"{path}: {response.StatusCode}");
        JsonElement id = (await response.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("id");
        Assert.Equal($"/{path}/{id}", response.Headers.Location?.OriginalString);
        return id;
    }

    private static async Task ExpectNoContentAsync(
        HttpClient client, HttpMethod method, string path, Guid actor, string permission, object? input, CancellationToken ct)
    {
        using HttpResponseMessage response = await SendContractAsync(client, method, path, actor, permission, ct, input);
        Assert.True(response.StatusCode == HttpStatusCode.NoContent, $"{method} {path}: {response.StatusCode}");
        Assert.Empty(await response.Content.ReadAsByteArrayAsync(ct));
    }
}
