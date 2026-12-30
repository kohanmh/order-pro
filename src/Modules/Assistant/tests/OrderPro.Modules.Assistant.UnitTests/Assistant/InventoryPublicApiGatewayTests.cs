using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Infrastructure.Http;
using OrderPro.Modules.Inventory.PublicApi;

namespace OrderPro.Modules.Assistant.UnitTests.Assistant;

public sealed class InventoryPublicApiGatewayTests
{
    [Fact]
    public async Task Inventory_tool_routes_use_typed_api_and_never_fall_back_to_http()
    {
        var context = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", Guid.NewGuid().ToString())], "Test")) };
        context.Request.Headers.Authorization = "Bearer synthetic-token";
        var api = new Fixture();
        var adapter = new InventoryPublicApiGateway(api, new HttpContextAccessor { HttpContext = context });
        var gateway = new HttpAssistantGateway(new NoNetwork(), NullLogger<HttpAssistantGateway>.Instance, inventory: adapter);
        CancellationToken ct = TestContext.Current.CancellationToken;
        Guid product = Guid.NewGuid(), store = Guid.NewGuid(), branch = Guid.NewGuid();
        string body = JsonSerializer.Serialize(new { storeId = store, vendorBranchId = branch, productIds = new[] { product } });
        Result<string> availability = await gateway.SendAsync("Assistant.Inventory", "POST", "v1/inventory/assistant/customer/products/availability", "synthetic-token", body, ct);
        Assert.True(availability.IsSuccess);
        using var json = JsonDocument.Parse(availability.Value);
        Assert.Equal(3m, json.RootElement.GetProperty("items")[0].GetProperty("available").GetDecimal());
        Assert.True((await gateway.SendAsync("Assistant.Inventory", "GET", $"v1/inventory/assistant/customer/incoming?productId={product:D}", "synthetic-token", null, ct)).IsSuccess);
        Assert.True((await gateway.SendAsync("Assistant.Inventory", "GET", "v1/inventory/assistant/customer/incoming", "wrong-token", null, ct)).IsFailure);
        Assert.True((await gateway.SendAsync("Assistant.Inventory", "GET", "v1/inventory/unknown", "synthetic-token", null, ct)).IsFailure);
        Assert.Equal(2, api.Calls);
    }

    private sealed class Fixture : IInventoryAssistantApi
    {
        public int Calls { get; private set; }
        public Task<Result<InventoryAssistantIncoming>> GetCustomerIncomingAsync(Guid? productId, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(Result.Success(new InventoryAssistantIncoming([], DateTime.UtcNow)));
        }
        public Task<Result<IReadOnlyList<InventoryCustomerAvailability>>> GetCustomerAvailabilityAsync(Guid storeId, Guid? vendorBranchId, IReadOnlyList<Guid> productIds, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(Result.Success<IReadOnlyList<InventoryCustomerAvailability>>([new(productIds[0], storeId, 3m, 1)]));
        }
        public Task<Result<InventoryAssistantAvailability>> GetAdminAvailabilityAsync(Guid productId, CancellationToken cancellationToken) => throw new NotSupportedException();
    }
    private sealed class NoNetwork : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => throw new InvalidOperationException("Inventory must not make an HTTP request.");
    }
}
