using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using OrderPro.Modules.Assistant.Application.Abstractions.Http;
using OrderPro.Modules.Assistant.Application.Abstractions.Safety;

namespace OrderPro.Modules.Assistant.Infrastructure.Safety;

internal sealed class HttpAssistantAnalytics(IAssistantHttpGateway http) : IAssistantAnalytics
{
    private static readonly HashSet<string> SearchTools = new(StringComparer.OrdinalIgnoreCase)
    {
        "search_products", "browse_catalog", "fill_shelf_from_filters"
    };

    private static readonly HashSet<string> ProductTools = new(StringComparer.OrdinalIgnoreCase)
    {
        "check_availability", "suggest_substitutes", "list_incoming_stock", "get_product_prices"
    };

    public async Task RecordToolAsync(
        string toolName,
        string argumentsJson,
        string resultJson,
        Guid userId,
        Guid customerId,
        Guid storeId,
        string bearer,
        CancellationToken cancellationToken)
    {
        try
        {
            using var argsDoc = JsonDocument.Parse(string.IsNullOrWhiteSpace(argumentsJson) ? "{}" : argumentsJson);
            using var resultDoc = JsonDocument.Parse(string.IsNullOrWhiteSpace(resultJson) ? "{}" : resultJson);
            if (resultDoc.RootElement.TryGetProperty("error", out _))
            {
                return;
            }

            string eventType;
            string eventKey;
            string payload;
            if (SearchTools.Contains(toolName))
            {
                string query = Read(argsDoc.RootElement, "query")
                    + Read(argsDoc.RootElement, "brand")
                    + Read(argsDoc.RootElement, "category_slug");
                eventType = "search_performed";
                eventKey = DayKey("as", userId, toolName, query);
                payload = JsonSerializer.Serialize(new { query, surface = "assistant", tool = toolName });
            }
            else if (ProductTools.Contains(toolName))
            {
                string productId = Read(argsDoc.RootElement, "product_id");
                if (productId.Length == 0)
                {
                    productId = Read(argsDoc.RootElement, "productId");
                }

                if (productId.Length == 0)
                {
                    return;
                }

                eventType = "product_viewed";
                eventKey = DayKey("apv", userId, productId);
                payload = JsonSerializer.Serialize(new { productId, surface = "assistant", tool = toolName });
            }
            else
            {
                return;
            }

            await http.SendAsync(
                "Assistant.MarketingIntel",
                "POST",
                "v1/marketing-intel/events",
                bearer,
                JsonSerializer.Serialize(new
                {
                    name = eventType,
                    customerId,
                    userId,
                    payloadJson = payload,
                    eventKey
                }),
                cancellationToken);
        }
        catch (Exception)
        {
            // Analytics must never break a tool call.
        }
    }

    private static string Read(JsonElement root, string name) =>
        root.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? string.Empty
            : string.Empty;

    private static string DayKey(string prefix, Guid userId, params string[] parts)
    {
        string tail = string.Join(':', parts.Where(static p => !string.IsNullOrWhiteSpace(p)));
        string digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(tail)))[..12].ToLowerInvariant();
        string key = $"{prefix}:{userId:N}:{digest}:{DateTime.UtcNow:yyyy-MM-dd}";
        return key.Length <= 64 ? key : key[..64];
    }
}
