using System.Globalization;
using System.Text;
using System.Text.Json;

namespace OrderPro.Modules.Assistant.Domain;

public static class CartReadReply
{
    public static bool IsShowRequest(string? userText)
    {
        string text = userText ?? string.Empty;
        if (!text.Contains("سبد", StringComparison.Ordinal))
        {
            return false;
        }

        if (text.Contains("اضافه", StringComparison.Ordinal)
            || text.Contains("حذف", StringComparison.Ordinal)
            || text.Contains("بردار", StringComparison.Ordinal))
        {
            return false;
        }

        return text.Contains("نشان", StringComparison.Ordinal)
            || text.Contains("ببین", StringComparison.Ordinal)
            || text.Contains("وضعیت", StringComparison.Ordinal);
    }

    public static string Compose(string? toolJson)
    {
        if (string.IsNullOrWhiteSpace(toolJson))
        {
            return "خواندن سبد انجام نشد. پاسخی از سرویس سبد نرسید.";
        }

        try
        {
            using var document = JsonDocument.Parse(toolJson);
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return "خواندن سبد انجام نشد. پاسخ سرویس سبد قابل خواندن نیست.";
            }

            if (IsExplicitFailure(root))
            {
                string reason = FailureReason(ReadString(root, "error"), ReadString(root, "detail"));
                return string.IsNullOrWhiteSpace(reason)
                    ? "خواندن سبد انجام نشد."
                    : $"خواندن سبد انجام نشد. {reason}";
            }

            List<CartLine> lines = ReadLines(root);
            if (lines.Count == 0)
            {
                return "سبد خرید خالی است. تعداد اقلام صفر و مبلغ صفر است.";
            }

            long subtotal = ReadLong(root, "subtotalMinorUnits");
            long total = ReadLong(root, "totalMinorUnits");
            var text = new StringBuilder("وضعیت سبد خرید:");
            foreach (CartLine line in lines)
            {
                text.Append(' ');
                text.Append(line.Name);
                text.Append("، تعداد ");
                text.Append(line.Quantity.ToString(CultureInfo.InvariantCulture));
                text.Append("، مبلغ ");
                text.Append(line.Amount.ToString(CultureInfo.InvariantCulture));
                text.Append(" ریال.");
            }

            text.Append(" جمع جزء ");
            text.Append(subtotal.ToString(CultureInfo.InvariantCulture));
            text.Append(" ریال و مبلغ قابل پرداخت ");
            text.Append(total.ToString(CultureInfo.InvariantCulture));
            text.Append(" ریال.");
            return text.ToString();
        }
        catch (JsonException)
        {
            return "خواندن سبد انجام نشد. پاسخ سرویس سبد قابل خواندن نیست.";
        }
    }

    private static string FailureReason(string code, string detail)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return detail;
        }

        if (string.IsNullOrWhiteSpace(detail))
        {
            return code;
        }

        return code + ": " + detail;
    }

    private static bool IsExplicitFailure(JsonElement root) =>
        root.TryGetProperty("success", out JsonElement success) && success.ValueKind == JsonValueKind.False;

    private static List<CartLine> ReadLines(JsonElement root)
    {
        var lines = new List<CartLine>();
        if (root.TryGetProperty("vendorBranches", out JsonElement branches) && branches.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement branch in branches.EnumerateArray())
            {
                AppendItems(branch, lines);
            }
        }

        AppendItems(root, lines);
        return lines;
    }

    private static void AppendItems(JsonElement parent, List<CartLine> lines)
    {
        if (!parent.TryGetProperty("items", out JsonElement items) || items.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        foreach (JsonElement item in items.EnumerateArray())
        {
            string name = "کالا";
            if (item.TryGetProperty("product", out JsonElement product))
            {
                name = ReadString(product, "name");
            }

            if (string.IsNullOrWhiteSpace(name))
            {
                name = ReadString(item, "productName");
            }

            if (string.IsNullOrWhiteSpace(name))
            {
                name = "کالا";
            }

            int quantity = (int)ReadLong(item, "quantity");
            long amount = ReadLong(item, "totalMinorUnits");
            if (amount == 0)
            {
                amount = ReadLong(item, "unitPriceMinorUnits");
            }

            lines.Add(new CartLine(name, quantity, amount));
        }
    }

    private static string ReadString(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(name, out JsonElement value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? string.Empty
            : string.Empty;

    private static long ReadLong(JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out JsonElement value))
        {
            return 0;
        }

        return value.TryGetInt64(out long number) ? number : 0;
    }

    private readonly record struct CartLine(string Name, int Quantity, long Amount);
}
