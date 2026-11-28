namespace OrderPro.Modules.Finance.Domain.Wallets;

public static class WalletReceiptPathPolicy
{
    public static string? Normalize(string? path)
    {
        string value = (path ?? string.Empty).Trim().Replace('\\', '/').TrimStart('/');
        if (value.StartsWith("wallet_receipts/", StringComparison.OrdinalIgnoreCase))
        {
            value = value[16..];
        }

        string[] segments = value.Split('/', StringSplitOptions.RemoveEmptyEntries);
        return segments.Length == 0 || segments.Any(x => x is "." or ".." || x.Any(char.IsControl))
            ? null
            : "wallet_receipts/" + string.Join('/', segments);
    }
}
