using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Infrastructure.Json;

namespace OrderPro.Modules.Assistant.Infrastructure.Ordering;

internal static class AssistantCartReply
{
    internal const string NotChanged =
        "افزودن محصول به سبد انجام نشد. سبد تغییر نکرد و جمع آن صفر ماند.";

    internal const string Internal =
        "افزودن محصول به سبد انجام نشد. سرویس سفارش خطای داخلی داد و هیچ خطی در سبد ثبت نشد.";

    public static Result<string> FromTransportFailure(string body)
    {
        string message = Explain(body);
        string json = JsonSerializer.Serialize(
            new { success = false, message, detail = Trim(body) },
            AssistantJson.Web);
        return json;
    }

    public static string Skipped(JsonElement snapshot)
    {
        string? reason = FirstSkipReason(snapshot);
        return string.IsNullOrWhiteSpace(reason)
            ? NotChanged
            : $"افزودن محصول به سبد انجام نشد ({reason}). سبد تغییر نکرد.";
    }

    private static string Explain(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return NotChanged;
        }

        try
        {
            using var document = JsonDocument.Parse(body);
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return LooksInternal(body) ? Internal : NotChanged;
            }

            int status = root.TryGetProperty("status", out JsonElement statusValue) && statusValue.TryGetInt32(out int code)
                ? code
                : 0;
            string title = ReadString(root, "title");
            string detail = ReadString(root, "detail");
            if (status == 500 || LooksInternal(title) || LooksInternal(detail))
            {
                return Internal;
            }

            if (!string.IsNullOrWhiteSpace(detail) && detail != title)
            {
                return $"افزودن محصول به سبد انجام نشد. {detail}";
            }

            return string.IsNullOrWhiteSpace(title) ? NotChanged : $"افزودن محصول به سبد انجام نشد. {title}";
        }
        catch (JsonException)
        {
            return LooksInternal(body) ? Internal : NotChanged;
        }
    }

    private static string? FirstSkipReason(JsonElement snapshot)
    {
        if (!snapshot.TryGetProperty("skipped", out JsonElement skipped)
            && !snapshot.TryGetProperty("Skipped", out skipped))
        {
            return null;
        }

        if (skipped.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        foreach (JsonElement line in skipped.EnumerateArray())
        {
            string reason = ReadString(line, "reason");
            if (string.IsNullOrWhiteSpace(reason))
            {
                reason = ReadString(line, "Reason");
            }

            if (!string.IsNullOrWhiteSpace(reason))
            {
                return reason;
            }
        }

        return null;
    }

    private static string ReadString(JsonElement element, string name) =>
        element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? string.Empty
            : string.Empty;

    private static bool LooksInternal(string text) =>
        text.Contains("Internal Server Error", StringComparison.OrdinalIgnoreCase)
        || text.Contains("خطای داخلی", StringComparison.Ordinal);

    private static string Trim(string body) => body.Length <= 800 ? body : body[..800];
}
