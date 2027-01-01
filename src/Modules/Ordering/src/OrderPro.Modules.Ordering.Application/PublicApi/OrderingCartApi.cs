using OrderPro.BuildingBlocks.Application.Composition;
using System.Text.Json;
using MediatR;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Carts.Commands.AddProductsToCart;
using OrderPro.Modules.Ordering.Application.Carts.Commands.CheckoutCart;
using OrderPro.Modules.Ordering.Application.Carts.Commands.PreviewCheckout;
using OrderPro.Modules.Ordering.Application.Carts.Commands.RemoveCartItem;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCarts;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;
using OrderPro.Modules.Ordering.Application.Orders.Commands.ReorderOrder;
using OrderPro.Modules.Ordering.Application.Orders.Queries.GetOrder;
using OrderPro.Modules.Ordering.Application.Orders.Queries.GetOrders;
using OrderPro.Modules.Ordering.PublicApi;

namespace OrderPro.Modules.Ordering.Application.PublicApi;

[ModulePublicApi(typeof(IOrderingCartApi))]
internal sealed class OrderingCartApi(ISender sender) : IOrderingCartApi
{
    private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);

    public async Task<Result<string>> ListCartsAsync(
        Guid actorUserId,
        Guid storeId,
        string bearerToken,
        CancellationToken cancellationToken = default)
    {
        Result<IReadOnlyList<CartListItemResponse>> result =
            await sender.Send(new GetCartsQuery(actorUserId, storeId, bearerToken), cancellationToken);
        return Serialize(result);
    }

    public async Task<Result<string>> AddProductsAsync(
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
        Result<ReorderResultResponse> result = await sender.Send(
            new AddProductsToCartCommand(
                actorUserId,
                bearerToken,
                customerId,
                storeId,
                [.. lines.Select(line => new ProductCartLine(line.ProductId, line.Quantity))],
                idempotencyKey,
                allowPartialStockFailures,
                pricingUserId,
                isVisitorSession),
            cancellationToken);
        return Serialize(result);
    }

    public async Task<Result<string>> RemoveCartItemAsync(
        Guid actorUserId,
        Guid cartId,
        Guid itemId,
        string idempotencyKey,
        string bearerToken,
        CancellationToken cancellationToken = default)
    {
        Result<CartResponse> result = await sender.Send(
            new RemoveCartItemCommand(actorUserId, bearerToken, cartId, itemId, idempotencyKey),
            cancellationToken);
        return Serialize(result);
    }

    public async Task<Result<string>> GetRecentOrdersAsync(
        Guid actorUserId,
        Guid customerId,
        Guid storeId,
        int limit,
        string bearerToken,
        string? search = null,
        CancellationToken cancellationToken = default)
    {
        Result<GetOrdersPageResponse> result = await sender.Send(
            new GetOrdersQuery(
                actorUserId,
                SessionActorUserId: null,
                customerId,
                storeId,
                FilterByCreator: false,
                bearerToken,
                Search: string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
                Math.Clamp(limit, 1, 20),
                Cursor: null,
                Status: null),
            cancellationToken);
        return Serialize(result);
    }

    public async Task<Result<string>> PreviewCheckoutAsync(
        Guid actorUserId,
        Guid cartId,
        string bearerToken,
        string bodyJson,
        Guid pricingUserId = default,
        bool isVisitorSession = false,
        CancellationToken cancellationToken = default)
    {
        CheckoutBody body = ReadCheckoutBody(bodyJson);
        Result<CheckoutPreviewResponse> result = await sender.Send(
            new PreviewCheckoutCommand(
                actorUserId,
                bearerToken,
                cartId,
                body.VendorId,
                body.VendorBranchId,
                body.PaymentMethodId,
                body.DeliveryMethodId,
                body.MethodsOnly,
                pricingUserId,
                isVisitorSession),
            cancellationToken);
        return Serialize(result);
    }

    public async Task<Result<string>> ConfirmCheckoutAsync(
        Guid actorUserId,
        Guid orderUserId,
        Guid cartId,
        string bearerToken,
        string bodyJson,
        Guid? visitId = null,
        Guid pricingUserId = default,
        bool isVisitorSession = false,
        CancellationToken cancellationToken = default)
    {
        CheckoutBody body = ReadCheckoutBody(bodyJson);
        if (body.PaymentMethodId is null || body.DeliveryMethodId is null)
        {
            return Result.Failure<string>(Error.Problem(
                "Ordering.CheckoutIncomplete",
                "Payment and delivery methods are required."));
        }

        Result<CheckoutResponse> result = await sender.Send(
            new CheckoutCartCommand(
                actorUserId,
                orderUserId,
                visitId,
                bearerToken,
                cartId,
                body.PaymentMethodId.Value,
                body.DeliveryMethodId.Value,
                body.VendorId,
                body.VendorBranchId,
                body.Notes,
                body.CartRowVersion ?? string.Empty,
                body.IdempotencyKey ?? Guid.NewGuid().ToString("N"),
                pricingUserId,
                isVisitorSession),
            cancellationToken);
        return Serialize(result);
    }

    public async Task<Result<string>> GetOrderAsync(
        Guid actorUserId,
        Guid orderId,
        Guid customerId,
        Guid storeId,
        string bearerToken,
        CancellationToken cancellationToken = default)
    {
        Result<OrderResponse> result = await sender.Send(
            new GetOrderQuery(
                actorUserId,
                SessionActorUserId: null,
                orderId,
                customerId,
                storeId,
                FilterByCreator: false,
                bearerToken),
            cancellationToken);
        return Serialize(result);
    }

    public async Task<Result<string>> ReorderAsync(
        Guid actorUserId,
        Guid orderId,
        Guid storeId,
        string idempotencyKey,
        string bearerToken,
        Guid pricingUserId = default,
        bool isVisitorSession = false,
        CancellationToken cancellationToken = default)
    {
        Result<ReorderResultResponse> result = await sender.Send(
            new ReorderOrderCommand(
                actorUserId,
                bearerToken,
                orderId,
                storeId,
                idempotencyKey,
                pricingUserId,
                isVisitorSession),
            cancellationToken);
        return Serialize(result);
    }

    public async Task<Result<string>> GetCartDiscountSuggestionsAsync(
        Guid actorUserId,
        Guid cartId,
        string bearerToken,
        Guid pricingUserId = default,
        bool isVisitorSession = false,
        Guid? vendorBranchId = null,
        CancellationToken cancellationToken = default)
    {
        Result<CartDiscountSuggestionsPageResponse> result = await sender.Send(
            new GetCartDiscountSuggestionsQuery(
                actorUserId,
                cartId,
                bearerToken,
                VendorBranchId: vendorBranchId,
                PricingUserId: pricingUserId,
                IsVisitorSession: isVisitorSession),
            cancellationToken);
        return Serialize(result);
    }

    private static Result<string> Serialize<T>(Result<T> result) =>
        result.IsFailure
            ? Result.Failure<string>(result.Error)
            : Result.Success(JsonSerializer.Serialize(result.Value, WebJson));

    private static CheckoutBody ReadCheckoutBody(string bodyJson)
    {
        if (string.IsNullOrWhiteSpace(bodyJson))
        {
            return new CheckoutBody();
        }

        try
        {
            using var document = JsonDocument.Parse(bodyJson);
            JsonElement root = document.RootElement;
            return new CheckoutBody(
                ReadGuid(root, "vendorId") ?? ReadGuid(root, "VendorId"),
                ReadGuid(root, "vendorBranchId") ?? ReadGuid(root, "VendorBranchId"),
                ReadGuid(root, "paymentMethodId") ?? ReadGuid(root, "PaymentMethodId"),
                ReadGuid(root, "deliveryMethodId") ?? ReadGuid(root, "DeliveryMethodId"),
                ReadBool(root, "methodsOnly") || ReadBool(root, "MethodsOnly"),
                ReadString(root, "notes") ?? ReadString(root, "Notes"),
                ReadString(root, "cartRowVersion") ?? ReadString(root, "CartRowVersion"),
                ReadString(root, "idempotencyKey") ?? ReadString(root, "IdempotencyKey"));
        }
        catch (JsonException)
        {
            return new CheckoutBody();
        }
    }

    private static Guid? ReadGuid(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out JsonElement value) || value.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        return Guid.TryParse(value.GetString(), out Guid id) ? id : null;
    }

    private static string? ReadString(JsonElement root, string name) =>
        root.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static bool ReadBool(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out JsonElement value))
        {
            return false;
        }

        return value.ValueKind == JsonValueKind.True || value.ValueKind == JsonValueKind.String && bool.TryParse(value.GetString(), out bool parsed) && parsed;
    }

    private sealed record CheckoutBody(
        Guid? VendorId = null,
        Guid? VendorBranchId = null,
        Guid? PaymentMethodId = null,
        Guid? DeliveryMethodId = null,
        bool MethodsOnly = false,
        string? Notes = null,
        string? CartRowVersion = null,
        string? IdempotencyKey = null);
}
