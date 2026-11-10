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
        string key = (name ?? string.Empty).Trim().ToLowerInvariant() + "\n" + (arguments ?? string.Empty);
        return seen.Add(key);
    }
}
