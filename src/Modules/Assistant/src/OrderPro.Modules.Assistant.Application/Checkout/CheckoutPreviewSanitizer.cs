using System.Text;
using System.Text.Json;

namespace OrderPro.Modules.Assistant.Application.Checkout;

/// <summary>
/// Removes warehouse stock counts from checkout JSON sent to the customer or the model.
/// Gift option <c>quantity</c> is the offered amount and is kept.
/// </summary>
internal static class CheckoutPreviewSanitizer
{
    private static readonly HashSet<string> StockQuantityFields = new(StringComparer.OrdinalIgnoreCase)
    {
        "available", "availableQuantity", "onHand", "onHandQuantity", "reserved", "quarantined",
        "warehouseCount", "stock", "stockQuantity", "inventory", "inventoryQuantity", "branchAvailable",
        "inStock", "remainingQuantity", "existingCartQuantity", "requiredQuantity", "raw"
    };

    internal static string StripStockQuantities(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return json;
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            using var stream = new MemoryStream();
            using (var writer = new Utf8JsonWriter(stream))
            {
                Write(document.RootElement, writer);
            }

            return Encoding.UTF8.GetString(stream.ToArray());
        }
        catch (JsonException)
        {
            return json;
        }
    }

    private static void Write(JsonElement element, Utf8JsonWriter writer)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();
                foreach (JsonProperty property in element.EnumerateObject())
                {
                    if (StockQuantityFields.Contains(property.Name))
                    {
                        continue;
                    }

                    writer.WritePropertyName(property.Name);
                    Write(property.Value, writer);
                }

                writer.WriteEndObject();
                break;
            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (JsonElement item in element.EnumerateArray())
                {
                    Write(item, writer);
                }

                writer.WriteEndArray();
                break;
            default:
                element.WriteTo(writer);
                break;
        }
    }
}
