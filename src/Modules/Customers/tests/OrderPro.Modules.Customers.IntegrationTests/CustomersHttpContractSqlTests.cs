using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Asp.Versioning;
using Asp.Versioning.Builder;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.BuildingBlocks.Application.Caching;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.Modules.Customers.Domain.Provinces.Cities;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Fact]
    public Task HTTP_search_uses_the_authenticated_subject_and_admin_permission_with_real_SQL()
    {
        ServiceDescriptor[] registrations = [];
        return WithQueryCoverageAsync(async (provider, seed, ct) =>
        {
            await using WebApplication app = await StartContractServerAsync(registrations, ct);
            using HttpClient client = app.GetTestClient();
            const string customerSearch = "/v1/customers/search?limit=1";
            const string storeSearch = "/v1/stores/search?limit=1";
            using HttpResponseMessage anonymous = await client.GetAsync(customerSearch, ct);
            Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

            JsonElement member = await GetContractJsonAsync(client, customerSearch, seed.Member, null, ct);
            Assert.Equal(seed.Customer, Assert.Single(member.GetProperty("items").EnumerateArray()).GetProperty("id").GetGuid());
            Assert.False(member.GetProperty("hasNextPage").GetBoolean());
            Assert.Equal(JsonValueKind.Null, member.GetProperty("nextCursor").ValueKind);
            Assert.False(member.TryGetProperty("isSuccess", out _));
            JsonElement scoped = await GetContractJsonAsync(client, storeSearch, seed.Restricted, null, ct);
            Assert.Equal(seed.Store, Assert.Single(scoped.GetProperty("items").EnumerateArray()).GetProperty("id").GetGuid());
            Assert.False(scoped.GetProperty("hasNextPage").GetBoolean());

            JsonElement foreign = await GetContractJsonAsync(client, storeSearch + $"&customerId={seed.OtherCustomer:D}", seed.Member, null, ct);
            Assert.Empty(foreign.GetProperty("items").EnumerateArray());
            JsonElement admin = await GetContractJsonAsync(client, customerSearch, Guid.NewGuid(), "customers-read", ct);
            Assert.True(admin.GetProperty("hasNextPage").GetBoolean());
            Assert.Equal(JsonValueKind.String, admin.GetProperty("nextCursor").ValueKind);
            JsonElement adminStore = await GetContractJsonAsync(client, storeSearch + $"&customerId={seed.OtherCustomer:D}",
                Guid.NewGuid(), "customers-read", ct);
            Assert.Equal(seed.ForeignStore, Assert.Single(adminStore.GetProperty("items").EnumerateArray()).GetProperty("id").GetGuid());

            using HttpResponseMessage invalid = await SendContractAsync(client, HttpMethod.Get, customerSearch + "&cursor=invalid!", seed.Member, null, ct);
            await AssertProblemAsync(invalid, HttpStatusCode.BadRequest, "Customers.InvalidCursor", ct);
            using HttpResponseMessage notFound = await SendContractAsync(client, HttpMethod.Get,
                $"/v1/customers/{Guid.NewGuid():D}", seed.Member, "customers-read", ct);
            await AssertProblemAsync(notFound, HttpStatusCode.NotFound, "Customers.NotFound", ct);
            using HttpResponseMessage forbidden = await SendContractAsync(client, HttpMethod.Get,
                $"/v1/me/customers/{seed.OtherCustomer:D}/stores", seed.Member, "customer-profile:read", ct);
            await AssertProblemAsync(forbidden, HttpStatusCode.Forbidden, "Customers.StoreAccessDenied", ct);
        }, services => registrations = [.. services]);
    }

    [Fact]
    public Task HTTP_city_commands_validate_JSON_and_export_the_committed_city_using_the_existing_CSV_header()
    {
        ServiceDescriptor[] registrations = [];
        return WithDatabaseAsync(async (provider, ct) =>
        {
            QuerySeed seed = await SeedQueryCoverageAsync(provider, ct);
            await using WebApplication app = await StartContractServerAsync(registrations, ct);
            using HttpClient client = app.GetTestClient();
            var user = Guid.NewGuid();
            using HttpResponseMessage wrongVersion = await SendContractAsync(client, HttpMethod.Get,
                "/v2/cities?page=1&pageSize=10", user, "customers-geography", ct);
            Assert.Equal(HttpStatusCode.NotFound, wrongVersion.StatusCode);

            using HttpResponseMessage invalid = await SendContractAsync(client, HttpMethod.Post, "/v1/cities",
                user, "customers-geography", ct, new { ProvinceId = 0, Name = "" });
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
            Assert.Equal("application/problem+json", invalid.Content.Headers.ContentType?.MediaType);
            JsonElement problem = await invalid.Content.ReadFromJsonAsync<JsonElement>(ct);
            Assert.Contains(problem.GetProperty("errors").EnumerateArray(), error => error.GetProperty("code").GetString() == "NotEmptyValidator");
            Assert.Contains(problem.GetProperty("errors").EnumerateArray(), error => error.GetProperty("code").GetString() == "GreaterThanValidator");

            const string cityName = "شهر, \"قدیم\"";
            using HttpResponseMessage created = await SendContractAsync(client, HttpMethod.Post, "/v1/cities",
                user, "customers-geography", ct, new { ProvinceId = seed.Province, Name = cityName });
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
            JsonElement result = await created.Content.ReadFromJsonAsync<JsonElement>(ct);
            int cityId = result.GetProperty("id").GetInt32();
            Assert.Equal($"/cities/{cityId}", created.Headers.Location?.OriginalString);
            await VerifyCommandStateAsync(provider, async db =>
            {
                City city = await db.Set<City>().AsNoTracking().SingleAsync(row => row.Id == cityId, ct);
                Assert.Equal((seed.Province, cityName, true), (city.ProvinceId, city.Name, city.IsActive));
            });

            using HttpResponseMessage denied = await SendContractAsync(client, HttpMethod.Get, "/v1/customers/admin/export/cities",
                user, "customers-geography", ct);
            Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
            using HttpResponseMessage export = await SendContractAsync(client, HttpMethod.Get, "/v1/customers/admin/export/cities",
                user, "customers-export", ct);
            Assert.Equal(HttpStatusCode.OK, export.StatusCode);
            Assert.Equal("text/csv", export.Content.Headers.ContentType?.MediaType);
            Assert.Equal("cities.csv", export.Content.Headers.ContentDisposition?.FileNameStar);
            string csv = await export.Content.ReadAsStringAsync(ct);
            Assert.StartsWith("code,name,provinceCode,isActive" + Environment.NewLine, csv, StringComparison.Ordinal);
            Assert.Contains($"{cityId},\"شهر, \"\"قدیم\"\"\",THR,True" + Environment.NewLine, csv, StringComparison.Ordinal);
        }, services => registrations = [.. services], useDedicatedReadLogin: true);
    }

    private static async Task<WebApplication> StartContractServerAsync(ServiceDescriptor[] registrations, CancellationToken ct)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        // The broker scenarios start the Unified worker with their own broker configuration.
        foreach (ServiceDescriptor descriptor in registrations.Where(item => item.ServiceType != typeof(IHostedService)))
        {
            ((ICollection<ServiceDescriptor>)builder.Services).Add(descriptor);
        }
        builder.Services.AddMemoryCache();
        builder.Services.AddSingleton<ICacheService, ContractCache>();
        builder.Services.AddApiVersioning(options => options.ApiVersionReader = new UrlSegmentApiVersionReader());
        builder.Services.AddAuthentication("Test").AddScheme<AuthenticationSchemeOptions, ContractAuthentication>("Test", null);
        builder.Services.AddAuthorization(options =>
        {
            options.AddPolicy("customers-read", policy => policy.RequireClaim(CustomClaims.Permission, "customers-read"));
            options.AddPolicy("customer-profile:read", policy => policy.RequireClaim(CustomClaims.Permission, "customer-profile:read"));
            options.AddPolicy("customers-geography", policy => policy.RequireClaim(CustomClaims.Permission, "customers-geography"));
            options.AddPolicy("customers-export", policy => policy.RequireClaim(CustomClaims.Permission, "customers-export"));
            options.AddPolicy("customers-master-data", policy => policy.RequireClaim(CustomClaims.Permission, "customers-master-data"));
            options.AddPolicy("customers-credit", policy => policy.RequireClaim(CustomClaims.Permission, "customers-credit"));
            options.AddPolicy("customers-access", policy => policy.RequireClaim(CustomClaims.Permission, "customers-access"));
            options.AddPolicy("customers-manage", policy => policy.RequireClaim(CustomClaims.Permission, "customers-manage"));
        });
        WebApplication app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        ApiVersionSet versions = app.NewApiVersionSet().HasApiVersion(new ApiVersion(1, 0)).ReportApiVersions().Build();
        app.MapEndpoints(app.MapGroup("/v{version:apiVersion}").WithApiVersionSet(versions));
        try
        {
            await app.StartAsync(ct);
            return app;
        }
        catch
        {
            await app.DisposeAsync();
            throw;
        }
    }

    private static async Task<JsonElement> GetContractJsonAsync(
        HttpClient client, string path, Guid user, string? permission, CancellationToken ct)
    {
        using HttpResponseMessage response = await SendContractAsync(client, HttpMethod.Get, path, user, permission, ct);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"{path}: {response.StatusCode}");
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        return await response.Content.ReadFromJsonAsync<JsonElement>(ct);
    }

    private static async Task<HttpResponseMessage> SendContractAsync(
        HttpClient client, HttpMethod method, string path, Guid user, string? permission, CancellationToken ct,
        object? body = null, string? visitorHandle = null)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Add("X-Customers-Test-User", user.ToString("D"));
        if (permission is not null)
        {
            request.Headers.Add("X-Customers-Test-Permission", permission);
        }
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }
        if (visitorHandle is not null)
        {
            request.Headers.Add(VisitorStoreSessionContract.HeaderName, visitorHandle);
        }
        return await client.SendAsync(request, ct);
    }

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code, CancellationToken ct)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        JsonElement body = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
        Assert.Equal((code, (int)status), (body.GetProperty("title").GetString(), body.GetProperty("status").GetInt32()));
    }

    private sealed class ContractCache(IMemoryCache cache) : ICacheService
    {
        public Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(cache.Get<T>(key));
        }

        public Task SetAsync<T>(string key, T value, TimeSpan? expiration = null, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            cache.Set(key, value, expiration ?? TimeSpan.FromMinutes(1));
            return Task.CompletedTask;
        }

        public Task RemoveAsync(string key, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            cache.Remove(key);
            return Task.CompletedTask;
        }
    }

    private sealed class ContractAuthentication(
        IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder,
        VisitorStoreSession? visitor = null)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue("X-Customers-Test-User", out StringValues user))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }
            var identity = new ClaimsIdentity([new Claim(CustomClaims.Sub, user.ToString())], Scheme.Name);
            if (Request.Headers.TryGetValue("X-Customers-Test-Permission", out StringValues permission))
            {
                identity.AddClaim(new Claim(CustomClaims.Permission, permission.ToString()));
            }

            if (visitor is not null && Request.Headers.ContainsKey(VisitorStoreSessionContract.HeaderName))
            {
                identity.AddClaims(
                [
                    new Claim(VisitorStoreSessionContract.ActorClaim, visitor.ActorId.ToString("D")),
                    new Claim(VisitorStoreSessionContract.VisitClaim, visitor.VisitId.ToString("D")),
                    new Claim(VisitorStoreSessionContract.CustomerClaim, visitor.CustomerId.ToString("D")),
                    new Claim(VisitorStoreSessionContract.StoreClaim, visitor.StoreId.ToString("D"))
                ]);
            }

            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }
}
