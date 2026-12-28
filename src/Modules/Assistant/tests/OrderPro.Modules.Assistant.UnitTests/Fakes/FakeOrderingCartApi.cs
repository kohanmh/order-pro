using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.PublicApi;

namespace OrderPro.Modules.Assistant.UnitTests.Fakes;

internal sealed class FakeOrderingCartApi : IOrderingCartApi
{
    private readonly Result<string> _cart;
    private readonly Result<string>? _addResult;

    public FakeOrderingCartApi(string cartJson, Result<string>? addResult = null)
        : this(Result.Success(cartJson), addResult)
    {
    }

    public FakeOrderingCartApi(Result<string>? cart = null, Result<string>? addResult = null)
    {
        _cart = cart ?? Result.Success("""{"items":[]}""");
        _addResult = addResult;
    }

    public IReadOnlyList<(Guid ProductId, int Quantity)>? LastLines { get; private set; }

    public string? LastIdempotencyKey { get; private set; }

    public bool AllowPartial { get; private set; }

    public int GetCartCalls { get; private set; }

    public int AddCalls { get; private set; }

    public Task<Result<string>> ListCartsAsync(
        Guid actorUserId,
        Guid storeId,
        string bearerToken,
        CancellationToken cancellationToken = default)
    {
        GetCartCalls++;
        return Task.FromResult(_cart);
    }

    public Task<Result<string>> AddProductsAsync(
        Guid actorUserId,
        Guid customerId,
        Guid storeId,
        IReadOnlyList<OrderingCartProductLine> lines,
        string idempotencyKey,
        string bearerToken,
        bool allowPartialStockFailures = false,
        Guid pricingUserId = default,
        bool isVisitorSession = false,
        CancellationToken cancellationToken = default)
    {
        AddCalls++;
        LastLines = [.. lines.Select(line => (line.ProductId, line.Quantity))];
        LastIdempotencyKey = idempotencyKey;
        AllowPartial = allowPartialStockFailures;
        if (_addResult is not null)
        {
            return Task.FromResult(_addResult);
        }

        string json = JsonSerializer.Serialize(new
        {
            cartId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd"),
            added = lines.Select(line => new { productId = line.ProductId, quantity = line.Quantity }),
            skipped = Array.Empty<object>(),
            replayed = false
        });
        return Task.FromResult(Result.Success(json));
    }

    public Task<Result<string>> RemoveCartItemAsync(
        Guid actorUserId,
        Guid cartId,
        Guid itemId,
        string idempotencyKey,
        string bearerToken,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Success("{}"));

    public Task<Result<string>> GetRecentOrdersAsync(
        Guid actorUserId,
        Guid customerId,
        Guid storeId,
        int limit,
        string bearerToken,
        string? search = null,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Success("""{"items":[]}"""));

    public Task<Result<string>> PreviewCheckoutAsync(
        Guid actorUserId,
        Guid cartId,
        string bearerToken,
        string bodyJson,
        Guid pricingUserId = default,
        bool isVisitorSession = false,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Success("""{"ok":true}"""));

    public Task<Result<string>> GetOrderAsync(
        Guid actorUserId,
        Guid orderId,
        Guid customerId,
        Guid storeId,
        string bearerToken,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Success("{}"));

    public Task<Result<string>> ReorderAsync(
        Guid actorUserId,
        Guid orderId,
        Guid storeId,
        string idempotencyKey,
        string bearerToken,
        Guid pricingUserId = default,
        bool isVisitorSession = false,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Success("{}"));

    public Task<Result<string>> GetCartDiscountSuggestionsAsync(
        Guid actorUserId,
        Guid cartId,
        string bearerToken,
        Guid pricingUserId = default,
        bool isVisitorSession = false,
        Guid? vendorBranchId = null,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Success("{}"));

    public Task<Result<string>> ConfirmCheckoutAsync(
        Guid actorUserId,
        Guid orderUserId,
        Guid cartId,
        string bearerToken,
        string bodyJson,
        Guid? visitId = null,
        Guid pricingUserId = default,
        bool isVisitorSession = false,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Success("""{"orderId":"eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee","status":"Placed"}"""));
}
