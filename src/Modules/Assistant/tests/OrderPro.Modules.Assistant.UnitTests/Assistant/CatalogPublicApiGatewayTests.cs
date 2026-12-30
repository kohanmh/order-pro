using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Infrastructure.Http;
using OrderPro.Modules.Catalog.PublicApi;

namespace OrderPro.Modules.Assistant.UnitTests.Assistant;

public sealed class CatalogPublicApiGatewayTests
{
    [Fact]
    public async Task Catalog_tool_protocol_uses_only_typed_public_api_and_checks_authenticated_bearer()
    {
        var user = Guid.NewGuid();
        var customer = Guid.NewGuid();
        var store = Guid.NewGuid();
        var product = Guid.NewGuid();
        var context = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", user.ToString())], "Test"))
        };
        context.Request.Headers.Authorization = "Bearer synthetic-token";
        var api = new CatalogFixture(product);
        var adapter = new CatalogPublicApiGateway(api, new HttpContextAccessor { HttpContext = context });
        var gateway = new HttpAssistantGateway(new NoNetwork(), NullLogger<HttpAssistantGateway>.Instance, adapter);
        CancellationToken ct = TestContext.Current.CancellationToken;
        string scope = $"customerId={customer:D}&storeId={store:D}";
        string list = $"v1/catalog/products?page=1&pageSize=10&searchTerm=fruit&category=food&{scope}";
        Result<string> result = await gateway.SendAsync("Assistant.Catalog", "GET", list, "synthetic-token", null, ct);
        Assert.True(result.IsSuccess);
        using var cards = JsonDocument.Parse(result.Value);
        Assert.Equal(product, cards.RootElement.GetProperty("items")[0].GetProperty("id").GetGuid());
        Assert.Equal(new CatalogStorefrontRequest(user, customer, store), api.Scope);
        Assert.Equal("fruit", api.Term);
        Assert.True((await gateway.SendAsync("Assistant.Catalog", "GET", $"v1/catalog/products/{product:D}?{scope}", "synthetic-token", null, ct)).IsSuccess);
        Assert.True((await gateway.SendAsync("Assistant.Catalog", "GET", $"v1/catalog/products/{product:D}/substitutes?limit=8&{scope}", "synthetic-token", null, ct)).IsSuccess);
        Assert.True((await gateway.SendAsync("Assistant.Catalog", "GET", "v1/catalog/brands?page=1&pageSize=100&searchTerm=x", "synthetic-token", null, ct)).IsSuccess);
        Assert.True((await gateway.SendAsync("Assistant.Catalog", "POST", $"v1/catalog/products/by-ids?{scope}", "synthetic-token",
            JsonSerializer.Serialize(new { productIds = new[] { product } }), ct)).IsSuccess);
        Assert.Equal(5, api.Calls);
        Assert.True((await gateway.SendAsync("Assistant.Catalog", "GET", list, "different-token", null, ct)).IsFailure);
        Assert.True((await gateway.SendAsync("Assistant.Catalog", "GET", "v1/catalog/admin/products", "synthetic-token", null, ct)).IsFailure);
        Assert.Equal(5, api.Calls);
    }

    private sealed class NoNetwork : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => throw new InvalidOperationException("Catalog must not use a network client.");
    }

    private sealed class CatalogFixture(Guid product) : ICatalogStorefrontApi
    {
        public int Calls { get; private set; }
        public CatalogStorefrontRequest? Scope { get; private set; }
        public string? Term { get; private set; }
        private CatalogStorefrontCard Card => new(product, "Product", "Brand", 10m, true, true, "barcode", 0m, 0m, 1);

        public Task<Result<IReadOnlyList<CatalogStorefrontCard>>> SearchAsync(CatalogStorefrontRequest scope, CatalogStorefrontSearch request, CancellationToken cancellationToken = default)
        {
            Scope = scope;
            Term = request.SearchTerm;
            Calls++;
            return Task.FromResult(Result.Success<IReadOnlyList<CatalogStorefrontCard>>([Card]));
        }

        public Task<Result<IReadOnlyList<CatalogStorefrontCard>>> GetByIdsAsync(CatalogStorefrontRequest scope, IReadOnlyList<Guid> ids, CancellationToken cancellationToken = default)
        {
            Calls++;
            Assert.Contains(product, ids);
            return Task.FromResult(Result.Success<IReadOnlyList<CatalogStorefrontCard>>([Card]));
        }

        public Task<Result<CatalogStorefrontCard>> GetProductAsync(CatalogStorefrontRequest scope, Guid id, CancellationToken cancellationToken = default)
        {
            Calls++;
            Assert.Equal(product, id);
            return Task.FromResult(Result.Success(Card));
        }

        public Task<Result<IReadOnlyList<CatalogStorefrontCard>>> GetSubstitutesAsync(CatalogStorefrontRequest scope, Guid id, int limit, CancellationToken cancellationToken = default)
        {
            Calls++;
            Assert.Equal(8, limit);
            return Task.FromResult(Result.Success<IReadOnlyList<CatalogStorefrontCard>>([Card]));
        }

        public Task<Result<IReadOnlyList<CatalogBrandDirectoryItem>>> SearchBrandsAsync(Guid userId, string term, CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(Result.Success<IReadOnlyList<CatalogBrandDirectoryItem>>([new(product, "Brand", "brand")]));
        }
    }
}
