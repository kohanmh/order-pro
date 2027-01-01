using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Infrastructure.Http;
using OrderPro.Modules.SalesAi.PublicApi.FieldSales;

namespace OrderPro.Modules.Assistant.UnitTests.Assistant;

public sealed class SalesAiPublicApiGatewayTests
{
    [Fact]
    public async Task All_twelve_visitor_routes_use_typed_api_and_never_fall_back_to_http()
    {
        var customer = Guid.NewGuid();
        var store = Guid.NewGuid();
        var id = Guid.NewGuid();
        var actor = Guid.NewGuid();
        var context = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", actor.ToString())], "fixture"))
        };
        context.Request.Headers.Authorization = "Bearer fixture-token";
        var api = new FixtureApi();
        using ServiceProvider services = new ServiceCollection().AddSingleton<ISalesAiFieldSalesApi>(api).BuildServiceProvider();
        var adapter = new SalesAiPublicApiGateway(services.GetRequiredService<IServiceScopeFactory>(), new HttpContextAccessor { HttpContext = context });
        var network = new NoNetwork();
        var gateway = new HttpAssistantGateway(network, NullLogger<HttpAssistantGateway>.Instance, salesAi: adapter);
        CancellationToken ct = TestContext.Current.CancellationToken;
        string query = $"?customerId={customer:D}&storeId={store:D}";
        string body = JsonSerializer.Serialize(new { customerId = customer, storeId = store, productId = id,
            title = "fixture", score = 0.6m, amount = 12m, idempotencyKey = "stable-fixture", briefingId = id });
        (string Method, string Path, string Expected)[] calls =
        [
            ("GET", "opportunities" + query, "opportunities"),
            ("POST", "opportunities", "createOpportunity"),
            ("GET", "offers" + query + "&page=2&pageSize=20", "offers"),
            ("POST", "offers", "createOffer"),
            ("POST", $"offers/{id:D}/apply", "apply:stable-fixture"),
            ("POST", $"offers/{id:D}/reject", "reject"),
            ("GET", "policies", "policies"),
            ("GET", $"visits/{id:D}" + query, "visit"),
            ("POST", $"visits/{id:D}/complete", "complete"),
            ("POST", $"visits/{id:D}/prepare-draft", "prepare"),
            ("GET", "briefings?page=1&pageSize=10&day=2027-01-01", "briefings"),
            ("GET", "visits" + query, "visits")
        ];
        foreach ((string method, string path, string expected) in calls)
        {
            Result<string> result = await gateway.SendAsync("Assistant.SalesAi", method, "v1/sales-ai/" + path,
                "fixture-token", method == "POST" ? body : null, ct);
            Assert.True(result.IsSuccess, result.IsFailure ? path + ": " + result.Error.Code : null);
            Assert.Equal(expected, api.Last);
        }
        Assert.Equal(customer, api.Customer);
        Assert.Equal(store, api.Store);
        Assert.Equal(12, api.Calls);
        Assert.True((await gateway.SendAsync("Assistant.SalesAi", "GET", "v1/sales-ai/policies", "different-token", null, ct)).IsFailure);
        Assert.True((await gateway.SendAsync("Assistant.SalesAi", "GET", "v1/sales-ai/admin/policies", "fixture-token", null, ct)).IsFailure);
        Assert.True((await gateway.SendAsync("Assistant.SalesAi", "POST", "v1/sales-ai/offers", "fixture-token", "{", ct)).IsFailure);
        Assert.Equal(12, api.Calls);
        Assert.Equal(0, network.Calls);
    }

    private sealed class NoNetwork : IHttpClientFactory
    {
        public int Calls { get; private set; }
        public HttpClient CreateClient(string name)
        {
            Calls++;
            throw new InvalidOperationException("SalesAi must not use a network client.");
        }
    }

    private sealed class FixtureApi : ISalesAiFieldSalesApi
    {
        public int Calls { get; private set; }
        public string Last { get; private set; } = "";
        public Guid Customer { get; private set; }
        public Guid Store { get; private set; }
        private Task<Result<string>> Capture(string name, Guid? customer = null, Guid? store = null)
        {
            Calls++; Last = name;
            Customer = customer ?? Customer; Store = store ?? Store;
            return Task.FromResult(Result.Success("{}"));
        }
        public Task<Result<string>> ListOpportunitiesAsync(Guid customerId, Guid storeId, CancellationToken cancellationToken) => Capture("opportunities", customerId, storeId);
        public Task<Result<string>> CreateOpportunityAsync(SalesAiOpportunityRequest request, CancellationToken cancellationToken) => Capture("createOpportunity", request.CustomerId, request.StoreId);
        public Task<Result<string>> ListOffersAsync(Guid customerId, Guid storeId, int page, int pageSize, CancellationToken cancellationToken)
        {
            Assert.Equal(2, page); Assert.Equal(20, pageSize);
            return Capture("offers", customerId, storeId);
        }
        public Task<Result<string>> CreateOfferAsync(SalesAiOfferRequest request, CancellationToken cancellationToken) => Capture("createOffer", request.CustomerId, request.StoreId);
        public Task<Result<string>> ApplyOfferAsync(Guid id, Guid customerId, Guid storeId, string? idempotencyKey, CancellationToken cancellationToken) => Capture("apply:" + idempotencyKey, customerId, storeId);
        public Task<Result<string>> RejectOfferAsync(Guid id, Guid customerId, Guid storeId, CancellationToken cancellationToken) => Capture("reject", customerId, storeId);
        public Task<Result<string>> ListPoliciesAsync(CancellationToken cancellationToken) => Capture("policies");
        public Task<Result<string>> GetVisitAsync(Guid id, Guid customerId, Guid storeId, CancellationToken cancellationToken) => Capture("visit", customerId, storeId);
        public Task<Result<string>> CompleteVisitAsync(Guid id, Guid customerId, Guid storeId, CancellationToken cancellationToken) => Capture("complete", customerId, storeId);
        public Task<Result<string>> PrepareVisitDraftAsync(Guid id, Guid customerId, Guid storeId, Guid? briefingId, CancellationToken cancellationToken)
        {
            Assert.Equal(id, briefingId);
            return Capture("prepare", customerId, storeId);
        }
        public Task<Result<string>> ListBriefingsAsync(int page, int pageSize, DateOnly? day, CancellationToken cancellationToken)
        {
            Assert.Equal(new DateOnly(2027, 1, 1), day);
            return Capture("briefings");
        }
        public Task<Result<string>> ListVisitsAsync(Guid customerId, Guid storeId, int page, int pageSize, CancellationToken cancellationToken) => Capture("visits", customerId, storeId);
    }
}