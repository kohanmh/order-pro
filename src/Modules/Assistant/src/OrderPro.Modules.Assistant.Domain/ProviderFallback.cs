namespace OrderPro.Modules.Assistant.Domain;

public static class ProviderFallback
{
    public const string Text = "پاسخ سرویس هوش مصنوعی آماده نشد. هیچ سفارش یا محصولی دوباره ثبت نشد.";
}

public sealed class ToolCallLedger
{
    private readonly HashSet<string> seen = new(StringComparer.Ordinal);

    public bool TryBegin(string? name, string? arguments)
    {
        string key = (name ?? string.Empty).Trim().ToLowerInvariant() + "\n" + Canonical(arguments);
        return seen.Add(key);
    }

    private static string Canonical(string? arguments)
    {
        if (string.IsNullOrWhiteSpace(arguments))
        {
            return string.Empty;
        }

        try
        {
            using var document = System.Text.Json.JsonDocument.Parse(arguments);
            return CanonicalNode(document.RootElement);
        }
        catch (System.Text.Json.JsonException)
        {
            return arguments.Trim();
        }
    }

    private static string CanonicalNode(System.Text.Json.JsonElement element) =>
        element.ValueKind switch
        {
            System.Text.Json.JsonValueKind.Object => "{" + string.Join(",", element.EnumerateObject().OrderBy(item => item.Name, StringComparer.Ordinal).Select(item => item.Name + ":" + CanonicalNode(item.Value))) + "}",
            System.Text.Json.JsonValueKind.Array => "[" + string.Join(",", element.EnumerateArray().Select(CanonicalNode)) + "]",
            _ => element.GetRawText()
        };
}
