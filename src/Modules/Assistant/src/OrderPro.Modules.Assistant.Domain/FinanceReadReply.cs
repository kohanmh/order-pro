using System.Globalization;
using System.Text.Json;

namespace OrderPro.Modules.Assistant.Domain;

public readonly record struct FinanceRead(string Text, string Source, bool HasAmounts);

public static class FinanceReadReply
{
    public const string Unavailable = "اطلاعات اعتبار در دسترس نیست";
    public const string WalletSource = "finance.wallet";
    public const string CreditSource = "finance.credit-account";

    public static bool IsRequest(string? userText)
    {
        string text = userText ?? string.Empty;
        return text.Contains("کیف پول", StringComparison.Ordinal)
            || text.Contains("اعتبار", StringComparison.Ordinal);
    }

    public static FinanceRead Compose(string? toolJson)
    {
        if (string.IsNullOrWhiteSpace(toolJson))
        {
            return new FinanceRead(Unavailable, "none", false);
        }

        try
        {
            using var document = JsonDocument.Parse(toolJson);
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return new FinanceRead(Unavailable, "none", false);
            }

            JsonElement wallet = Child(root, "wallet");
            JsonElement credit = Child(root, "credit");
            bool walletUnavailable = IsUnavailable(wallet);
            bool creditUnavailable = IsUnavailable(credit);
            long walletBalance = 0;
            long available = 0;
            bool hasWallet = !walletUnavailable && TryMoney(wallet, "balanceMinorUnits", out walletBalance);
            bool hasCredit = !creditUnavailable && TryMoney(credit, "availableMinorUnits", out available);

            if (root.TryGetProperty("success", out JsonElement success)
                && success.ValueKind == JsonValueKind.False
                && !hasWallet
                && !hasCredit)
            {
                return new FinanceRead(Unavailable, ReadSource(root), false);
            }
            TryMoney(credit, "limitMinorUnits", out long limit);
            if (!hasWallet && !hasCredit)
            {
                return new FinanceRead(Unavailable, ReadSource(root), false);
            }

            if (hasWallet && walletBalance < 0 || hasCredit && available < 0)
            {
                return new FinanceRead("مبلغ مالی نامعتبر است و نمایش داده نمی شود.", ReadSource(root), false);
            }

            bool currencyConfirmed = root.TryGetProperty("currencyConfirmed", out JsonElement currencyFlag)
                && currencyFlag.ValueKind == JsonValueKind.True;
            string unit = currencyConfirmed ? " ریال" : " و واحد پول تأیید نشده است";
            string walletText = hasWallet
                ? $"موجودی کیف پول {walletBalance.ToString(CultureInfo.InvariantCulture)}{unit}."
                : "اطلاعات کیف پول در دسترس نیست.";
            return new FinanceRead($"{walletText} {CreditText(hasCredit, available, limit, unit)}", ReadSource(root), true);
        }
        catch (JsonException)
        {
            return new FinanceRead(Unavailable, "none", false);
        }
    }

    public static bool ShowsOnlyToolAmounts(string reply, long walletBalance, long creditAvailable)
    {
        if (string.IsNullOrWhiteSpace(reply) || IsUnsafe(reply))
        {
            return false;
        }

        return reply.Contains(walletBalance.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)
            && reply.Contains(creditAvailable.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    public static string StripPlaceholders(string? text)
    {
        string value = text ?? string.Empty;
        if (IsUnsafe(value))
        {
            return Unavailable;
        }

        return value.Trim();
    }

    public static bool IsUnsafe(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        return text.Contains("[price-from-tool]", StringComparison.Ordinal)
            || text.Contains("[stock-from-tool]", StringComparison.Ordinal)
            || text.Contains("undefined", StringComparison.OrdinalIgnoreCase)
            || text.Contains("NaN", StringComparison.Ordinal)
            || text.Contains("null", StringComparison.OrdinalIgnoreCase);
    }

    private static string CreditText(bool hasCredit, long available, long limit, string unit)
    {
        if (!hasCredit)
        {
            return Unavailable;
        }

        string amount = available.ToString(CultureInfo.InvariantCulture);
        return available <= 0 && limit > 0
            ? $"اعتبار کافی نیست. اعتبار قابل استفاده {amount}{unit}."
            : $"اعتبار قابل استفاده {amount}{unit}.";
    }

    private static bool IsUnavailable(JsonElement element) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty("status", out JsonElement status)
        && status.ValueKind == JsonValueKind.String
        && string.Equals(status.GetString(), "unavailable", StringComparison.OrdinalIgnoreCase);

    private static string ReadSource(JsonElement root)
    {
        string source = root.TryGetProperty("source", out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? string.Empty
            : string.Empty;
        return string.IsNullOrWhiteSpace(source) ? WalletSource + "+" + CreditSource : source;
    }

    private static JsonElement Child(JsonElement root, string name) =>
        root.TryGetProperty(name, out JsonElement value) ? value : default;

    private static bool TryMoney(JsonElement element, string name, out long amount)
    {
        amount = 0;
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out JsonElement value))
        {
            return false;
        }

        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out amount))
        {
            return true;
        }

        return value.ValueKind == JsonValueKind.String
            && long.TryParse(value.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out amount);
    }
}
