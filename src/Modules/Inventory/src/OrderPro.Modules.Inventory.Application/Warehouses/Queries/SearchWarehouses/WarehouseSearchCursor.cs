using System.Text.Json;

namespace OrderPro.Modules.Inventory.Application.Warehouses.Queries.SearchWarehouses;

public sealed record WarehouseSearchCursor(
    string Name,
    Guid Id)
{
    public string Encode()
    {
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(this);

        return Convert.ToBase64String(bytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }

    public static WarehouseSearchCursor? Decode(string? cursor)
    {
        if (string.IsNullOrWhiteSpace(cursor))
        {
            return null;
        }

        try
        {
            string base64 = cursor
                .Replace('-', '+')
                .Replace('_', '/');

            base64 = base64.PadRight(
                base64.Length + (4 - base64.Length % 4) % 4,
                '=');

            byte[] bytes = Convert.FromBase64String(base64);

            return JsonSerializer.Deserialize<WarehouseSearchCursor>(bytes);
        }
        catch (FormatException)
        {
            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
