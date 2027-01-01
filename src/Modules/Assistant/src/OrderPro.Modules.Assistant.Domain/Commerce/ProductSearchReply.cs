using System.Globalization;
using System.Text;
using System.Text.Json;

namespace OrderPro.Modules.Assistant.Domain;

public static class ProductSearchReply
{
    public static bool IsRequest(string? userText)
    {
        string text = userText ?? string.Empty;
        if (text.Contains("سبد", StringComparison.Ordinal)
            || text.Contains("تغییر", StringComparison.Ordinal)
            || text.Contains("عوض", StringComparison.Ordinal))
        {
            return false;
        }

        return text.Contains("قیمت", StringComparison.Ordinal)
            || text.Contains("موجودی", StringComparison.Ordinal)
            || text.Contains("محصول", StringComparison.Ordinal)
            || text.Contains("بارکد", StringComparison.Ordinal)
            || text.Contains("barcode", StringComparison.OrdinalIgnoreCase);
    }

    public static string Compose(string? toolJson)
    {
        if (string.IsNullOrWhiteSpace(toolJson) || IsUnsafe(toolJson))
        {
            return "جستجوی محصول انجام نشد. پاسخ سرویس محصول قابل خواندن نیست.";
        }

        try
        {
            using var document = JsonDocument.Parse(toolJson);
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return "جستجوی محصول انجام نشد. پاسخ سرویس محصول قابل خواندن نیست.";
            }

            if (root.TryGetProperty("success", out JsonElement success) && success.ValueKind == JsonValueKind.False)
            {
                string detail = FirstText(root, "detail", "error");
                return string.IsNullOrWhiteSpace(detail)
                    ? "جستجوی محصول انجام نشد."
                    : "جستجوی محصول انجام نشد. " + detail;
            }

            if (!root.TryGetProperty("items", out JsonElement items) || items.ValueKind != JsonValueKind.Array)
            {
                return "محصولی پیدا نشد. محصول ناموجود است.";
            }

            var lines = new List<string>();
            foreach (JsonElement item in items.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.Object)
                {
                    lines.Add(Describe(item));
                }
            }

            if (lines.Count == 0)
            {
                return "محصولی پیدا نشد. محصول ناموجود است.";
            }

            var text = new StringBuilder();
            if (lines.Count > 1)
            {
                text.Append("چند محصول مشابه پیدا شد.");
            }

            foreach (string line in lines)
            {
                if (text.Length > 0)
                {
                    text.Append(' ');
                }

                text.Append(line);
            }

            string reply = text.ToString().Trim();
            return IsUnsafe(reply) ? "جستجوی محصول انجام نشد. پاسخ سرویس محصول قابل خواندن نیست." : reply;
        }
        catch (JsonException)
        {
            return "جستجوی محصول انجام نشد. پاسخ سرویس محصول قابل خواندن نیست.";
        }
    }

    private static string Describe(JsonElement item)
    {
        var parts = new List<string>();
        string name = FirstText(item, "name");
        parts.Add(AccessGuard.SafeName(string.IsNullOrWhiteSpace(name) ? "محصول" : name));
        if (ReadBool(item, "isActive") == false)
        {
            parts.Add("غیرفعال است");
        }

        if (ReadBool(item, "inStock") == false)
        {
            parts.Add("موجودی ندارد");
        }
        else if (ReadBool(item, "inStock") == true)
        {
            parts.Add("موجودی: موجود است");
        }

        string skip = FirstText(item, "skipReason");
        if (!string.IsNullOrWhiteSpace(skip))
        {
            parts.Add("ناموجود است");
            parts.Add(skip);
        }

        if (!TryMoney(item, "price", out decimal price))
        {
            parts.Add("قیمت ثبت نشده است");
        }
        else
        {
            parts.Add("قیمت " + Money(price) + " ریال است");
        }

        if (TryMoney(item, "vendorPrice", out decimal vendor))
        {
            parts.Add("قیمت تامین کننده " + Money(vendor) + " ریال است");
        }

        if (TryMoney(item, "discountPercent", out decimal discount) && discount > 0)
        {
            parts.Add("تخفیف " + Money(discount) + " درصد است");
        }

        if (TryMoney(item, "taxPercent", out decimal tax) && tax > 0)
        {
            parts.Add("مالیات " + Money(tax) + " درصد است");
        }

        string barcode = FirstText(item, "barcode");
        if (!string.IsNullOrWhiteSpace(barcode))
        {
            parts.Add("بارکد " + barcode);
        }

        return string.Join("، ", parts) + ".";
    }

    private static string Money(decimal amount) =>
        amount.ToString("0.################", CultureInfo.InvariantCulture);

    private static bool? ReadBool(JsonElement item, string name)
    {
        if (!item.TryGetProperty(name, out JsonElement value))
        {
            return null;
        }

        if (value.ValueKind == JsonValueKind.True)
        {
            return true;
        }

        return value.ValueKind == JsonValueKind.False ? false : null;
    }

    private static bool TryMoney(JsonElement item, string name, out decimal amount)
    {
        amount = 0;
        if (!item.TryGetProperty(name, out JsonElement value) || value.ValueKind == JsonValueKind.Null)
        {
            return false;
        }

        return value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out amount);
    }

    private static string FirstText(JsonElement item, params string[] names)
    {
        foreach (string name in names)
        {
            if (item.TryGetProperty(name, out JsonElement value)
                && value.ValueKind == JsonValueKind.String)
            {
                string text = (value.GetString() ?? string.Empty).Trim();
                if (!IsUnsafe(text) && !AccessGuard.IsInjection(text) && text.Length > 0)
                {
                    return text;
                }
            }
        }

        return string.Empty;
    }

    private static bool IsUnsafe(string text) =>
        text.Contains("undefined", StringComparison.OrdinalIgnoreCase)
        || text.Contains("NaN", StringComparison.Ordinal)
        || text.Contains("[price-from-tool]", StringComparison.Ordinal)
        || text.Contains("[stock-from-tool]", StringComparison.Ordinal);
}
