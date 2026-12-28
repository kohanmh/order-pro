using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.PublicApi;

/// <summary>
/// In-process cart/checkout surface for peer modules (Assistant).
/// JSON payloads match the customer HTTP cart/order contracts (camelCase).
/// </summary>
public interface IOrderingCartApi
{
    Task<Result<string>> ListCartsAsync(
        Guid actorUserId,
        Guid storeId,
        string bearerToken,
        CancellationToken cancellationToken = default);

    Task<Result<string>> AddProductsAsync(
        Guid actorUserId,
        Guid customerId,
        Guid storeId,
        IReadOnlyList<OrderingCartProductLine> lines,
        string idempotencyKey,
        string bearerToken,
        bool allowPartialStockFailures = false,
        Guid pricingUserId = default,
        bool isVisitorSession = false,
        CancellationToken cancellationToken = default);

    Task<Result<string>> RemoveCartItemAsync(
        Guid actorUserId,
        Guid cartId,
        Guid itemId,
        string idempotencyKey,
        string bearerToken,
        CancellationToken cancellationToken = default);

    Task<Result<string>> GetRecentOrdersAsync(
        Guid actorUserId,
        Guid customerId,
        Guid storeId,
        int limit,
        string bearerToken,
        string? search = null,
        CancellationToken cancellationToken = default);

    Task<Result<string>> PreviewCheckoutAsync(
        Guid actorUserId,
        Guid cartId,
        string bearerToken,
        string bodyJson,
        Guid pricingUserId = default,
        bool isVisitorSession = false,
        CancellationToken cancellationToken = default);

    Task<Result<string>> ConfirmCheckoutAsync(
        Guid actorUserId,
        Guid orderUserId,
        Guid cartId,
        string bearerToken,
        string bodyJson,
        Guid? visitId = null,
        Guid pricingUserId = default,
        bool isVisitorSession = false,
        CancellationToken cancellationToken = default);

    Task<Result<string>> GetOrderAsync(
        Guid actorUserId,
        Guid orderId,
        Guid customerId,
        Guid storeId,
        string bearerToken,
        CancellationToken cancellationToken = default);

    Task<Result<string>> ReorderAsync(
        Guid actorUserId,
        Guid orderId,
        Guid storeId,
        string idempotencyKey,
        string bearerToken,
        Guid pricingUserId = default,
        bool isVisitorSession = false,
        CancellationToken cancellationToken = default);

    Task<Result<string>> GetCartDiscountSuggestionsAsync(
        Guid actorUserId,
        Guid cartId,
        string bearerToken,
        Guid pricingUserId = default,
        bool isVisitorSession = false,
        Guid? vendorBranchId = null,
        CancellationToken cancellationToken = default);
}

public sealed record OrderingCartProductLine(Guid ProductId, int Quantity);
