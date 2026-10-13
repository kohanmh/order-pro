using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Catalog;
using OrderPro.Modules.Assistant.Application.Abstractions.Data;
using OrderPro.Modules.Assistant.Application.Abstractions.Finance;
using OrderPro.Modules.Assistant.Application.Abstractions.Ordering;
using OrderPro.Modules.Assistant.Application.Abstractions.Tools;
using OrderPro.Modules.Assistant.Domain;

namespace OrderPro.Modules.Assistant.Infrastructure.Tools;

internal sealed class AssistantToolRegistry(
    IAssistantCatalogClient catalog,
    IAssistantOrderingClient ordering,
    IAssistantFinanceClient finance,
    IAssistantRepository store,
    IUnitOfWork unitOfWork) : IAssistantToolRegistry
{
    private static readonly HashSet<string> Known = new(StringComparer.OrdinalIgnoreCase)
    {
        "search_products",
        "get_cart",
        "add_to_cart",
        "remove_from_cart",
        "get_recent_orders",
        "get_wallet_and_credit",
        "propose_customer_memory"
    };

    private static readonly HashSet<string> Mutating = new(StringComparer.OrdinalIgnoreCase)
    {
        "add_to_cart",
        "remove_from_cart",
        "propose_customer_memory"
    };

    public IReadOnlyList<object> Schemas { get; } =
    [
        Schema("search_products", "Search catalog products in the active store scope.", new
        {
            type = "object",
            properties = new { query = new { type = "string" }, limit = new { type = "integer" } },
            required = new[] { "query" }
        }),
        Schema("get_cart", "Read the current cart for the active store.", new { type = "object", properties = new { } }),
        Schema("add_to_cart", "Add a product to the cart.", new
        {
            type = "object",
            properties = new
            {
                productId = new { type = "string" },
                quantity = new { type = "number" }
            },
            required = new[] { "productId", "quantity" }
        }),
        Schema("remove_from_cart", "Remove a product from the cart.", new
        {
            type = "object",
            properties = new { productId = new { type = "string" } },
            required = new[] { "productId" }
        }),
        Schema("get_recent_orders", "List recent orders for the customer/store.", new
        {
            type = "object",
            properties = new { limit = new { type = "integer" } }
        }),
        Schema("get_wallet_and_credit", "Read wallet balance and credit for the customer.", new { type = "object", properties = new { } }),
        Schema("propose_customer_memory", "Propose a durable customer preference memory.", new
        {
            type = "object",
            properties = new
            {
                category = new { type = "string" },
                value = new { type = "string" }
            },
            required = new[] { "category", "value" }
        })
    ];

    public bool IsKnown(string name) => Known.Contains(name);

    public bool IsMutating(string name) => Mutating.Contains(name);

    public async Task<Result<AssistantToolResult>> ExecuteAsync(
        string name,
        string argumentsJson,
        AssistantToolScope scope,
        CancellationToken cancellationToken)
    {
        if (!IsKnown(name))
        {
            return Result.Failure<AssistantToolResult>(AssistantErrors.UnknownTool);
        }

        using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(argumentsJson) ? "{}" : argumentsJson);
        JsonElement root = document.RootElement;
        string normalized = name.Trim().ToLowerInvariant();

        Result<string> payload = normalized switch
        {
            "search_products" => await SearchProducts(root, scope, cancellationToken),
            "get_cart" => await ordering.GetCartAsync(scope.Bearer, scope.StoreId, cancellationToken),
            "add_to_cart" => await AddToCart(root, scope, cancellationToken),
            "remove_from_cart" => await RemoveFromCart(root, scope, cancellationToken),
            "get_recent_orders" => await ordering.GetRecentOrdersAsync(
                scope.Bearer,
                scope.CustomerId,
                scope.StoreId,
                ReadInt(root, "limit", 5),
                cancellationToken),
            "get_wallet_and_credit" => await finance.GetWalletAndCreditAsync(scope.Bearer, scope.CustomerId, cancellationToken),
            "propose_customer_memory" => await ProposeMemory(root, scope, cancellationToken),
            _ => Result.Failure<string>(AssistantErrors.UnknownTool)
        };

        if (payload.IsFailure)
        {
            return Result.Failure<AssistantToolResult>(payload.Error);
        }

        return new AssistantToolResult(normalized, argumentsJson, payload.Value, IsMutating(normalized), true);
    }

    private async Task<Result<string>> SearchProducts(JsonElement root, AssistantToolScope scope, CancellationToken cancellationToken)
    {
        string query = ReadString(root, "query");
        Result<IReadOnlyList<AssistantProductHit>> hits = await catalog.SearchAsync(
            scope.Bearer,
            scope.CustomerId,
            scope.StoreId,
            query,
            ReadInt(root, "limit", 6),
            cancellationToken);
        return hits.IsFailure
            ? Result.Failure<string>(hits.Error)
            : JsonSerializer.Serialize(new { success = true, items = hits.Value });
    }

    private async Task<Result<string>> AddToCart(JsonElement root, AssistantToolScope scope, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(ReadString(root, "productId"), out Guid productId))
        {
            return Result.Failure<string>(AssistantErrors.Invalid);
        }

        decimal quantity = ReadDecimal(root, "quantity", 1);
        return await ordering.AddToCartAsync(scope.Bearer, scope.StoreId, productId, quantity, cancellationToken);
    }

    private async Task<Result<string>> RemoveFromCart(JsonElement root, AssistantToolScope scope, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(ReadString(root, "productId"), out Guid productId))
        {
            return Result.Failure<string>(AssistantErrors.Invalid);
        }

        return await ordering.RemoveFromCartAsync(scope.Bearer, scope.StoreId, productId, cancellationToken);
    }

    private async Task<Result<string>> ProposeMemory(JsonElement root, AssistantToolScope scope, CancellationToken cancellationToken)
    {
        if (!TryParseCategory(ReadString(root, "category"), out MemoryCategory category))
        {
            return Result.Failure<string>(AssistantErrors.Invalid);
        }

        Result<CustomerMemory> created = CustomerMemory.Propose(
            scope.UserId,
            scope.CustomerId,
            scope.StoreId,
            category,
            ReadString(root, "value"),
            DateTime.UtcNow,
            scope.TurnId);
        if (created.IsFailure)
        {
            return Result.Failure<string>(created.Error);
        }

        store.AddMemory(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return JsonSerializer.Serialize(new { success = true, memoryId = created.Value.Id, status = "Proposed" });
    }

    private static Dictionary<string, object> Schema(string name, string description, object parameters) => new()
    {
        ["type"] = "function",
        ["function"] = new Dictionary<string, object>
        {
            ["name"] = name,
            ["description"] = description,
            ["parameters"] = parameters
        }
    };

    private static string ReadString(JsonElement root, string name) =>
        root.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? string.Empty
            : string.Empty;

    private static int ReadInt(JsonElement root, string name, int fallback) =>
        root.TryGetProperty(name, out JsonElement value) && value.TryGetInt32(out int number)
            ? number
            : fallback;

    private static decimal ReadDecimal(JsonElement root, string name, decimal fallback) =>
        root.TryGetProperty(name, out JsonElement value) && value.TryGetDecimal(out decimal number)
            ? number
            : fallback;

    private static bool TryParseCategory(string value, out MemoryCategory category) =>
        Enum.TryParse(value.Replace("_", string.Empty), ignoreCase: true, out category);
}
