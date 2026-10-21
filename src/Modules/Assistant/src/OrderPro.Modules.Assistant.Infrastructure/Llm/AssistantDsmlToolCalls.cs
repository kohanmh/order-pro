using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using OrderPro.Modules.Assistant.Application.Abstractions.Llm;

namespace OrderPro.Modules.Assistant.Infrastructure.Llm;

internal static partial class AssistantDsmlToolCalls
{
    [GeneratedRegex(
        @"<\s*\|\s*DSML\s*\|\s*invoke\s+name\s*=\s*""(?<name>[^""]+)""\s*>(?<body>.*?)</\s*\|\s*DSML\s*\|\s*invoke\s*>",
        RegexOptions.IgnoreCase | RegexOptions.Singleline,
        250)]
    private static partial Regex InvokeRegex();

    [GeneratedRegex(
        @"<\s*\|\s*DSML\s*\|\s*parameter\s+name\s*=\s*""(?<name>[^""]+)""(?:\s+string\s*=\s*""(?<isString>true|false)"")?\s*>(?<value>.*?)</\s*\|\s*DSML\s*\|\s*parameter\s*>",
        RegexOptions.IgnoreCase | RegexOptions.Singleline,
        250)]
    private static partial Regex ParameterRegex();

    [GeneratedRegex(
        @"<\s*\|\s*DSML\s*\|\s*tool_calls\s*>.*?</\s*\|\s*DSML\s*\|\s*tool_calls\s*>",
        RegexOptions.IgnoreCase | RegexOptions.Singleline,
        250)]
    private static partial Regex ToolCallsBlockRegex();

    [GeneratedRegex(@"</?\s*\|\s*DSML\s*\|\s*[^>]*>", RegexOptions.IgnoreCase, 250)]
    private static partial Regex LeftoverTagRegex();

    public static bool LooksLikeMarkup(string? text) =>
        !string.IsNullOrWhiteSpace(text)
        && text.Contains("DSML", StringComparison.OrdinalIgnoreCase)
        && (text.Contains("tool_calls", StringComparison.OrdinalIgnoreCase)
            || text.Contains("invoke", StringComparison.OrdinalIgnoreCase));

    public static LlmCompletion Merge(string? content, IReadOnlyList<LlmToolCall> structured)
    {
        var calls = new List<LlmToolCall>(structured);
        string visible = content ?? string.Empty;
        if (TryParse(content, out IReadOnlyList<LlmToolCall> parsed, out string stripped))
        {
            calls.AddRange(parsed);
            visible = stripped;
        }
        else if (LooksLikeMarkup(content))
        {
            visible = Strip(content ?? string.Empty);
        }

        if (LooksLikeMarkup(visible))
        {
            visible = string.Empty;
        }

        return new LlmCompletion(string.IsNullOrWhiteSpace(visible) ? null : visible, calls);
    }

    public static bool TryParse(
        string? content,
        out IReadOnlyList<LlmToolCall> calls,
        out string visible)
    {
        visible = content ?? string.Empty;
        calls = [];
        if (string.IsNullOrWhiteSpace(content) || !LooksLikeMarkup(content))
        {
            return false;
        }

        string normalized = NormalizeDelimiters(content);
        var parsed = new List<LlmToolCall>();
        foreach (Match invoke in InvokeRegex().Matches(normalized))
        {
            string name = invoke.Groups["name"].Value.Trim();
            if (name.Length == 0)
            {
                continue;
            }

            parsed.Add(new LlmToolCall(
                $"dsml_{Guid.NewGuid():N}",
                name,
                ReadArguments(invoke.Groups["body"].Value)));
        }

        visible = Strip(normalized);
        if (parsed.Count == 0)
        {
            return false;
        }

        calls = parsed;
        return true;
    }

    public static string Strip(string text)
    {
        string normalized = NormalizeDelimiters(text);
        string withoutBlocks = ToolCallsBlockRegex().Replace(normalized, string.Empty);
        return LeftoverTagRegex().Replace(withoutBlocks, string.Empty).Trim();
    }

    /// <summary>
    /// DeepSeek/GapGPT emit U+FF5C fullwidth bars (<c>｜</c>) instead of ASCII <c>|</c>.
    /// </summary>
    private static string NormalizeDelimiters(string text) =>
        text.Replace('\uFF5C', '|');

    private static string ReadArguments(string body)
    {
        using var stream = new MemoryStream();
        using var writer = new Utf8JsonWriter(stream);
        writer.WriteStartObject();
        foreach (Match parameter in ParameterRegex().Matches(body))
        {
            string name = parameter.Groups["name"].Value.Trim();
            if (name.Length == 0)
            {
                continue;
            }

            string raw = parameter.Groups["value"].Value.Trim();
            bool asString = parameter.Groups["isString"].Success
                && string.Equals(parameter.Groups["isString"].Value, "true", StringComparison.OrdinalIgnoreCase);
            writer.WritePropertyName(name);
            WriteValue(writer, raw, asString);
        }

        writer.WriteEndObject();
        writer.Flush();
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static void WriteValue(Utf8JsonWriter writer, string raw, bool asString)
    {
        if (asString)
        {
            writer.WriteStringValue(raw);
            return;
        }

        if (raw.Length == 0)
        {
            writer.WriteNullValue();
            return;
        }

        try
        {
            using var document = JsonDocument.Parse(raw);
            document.RootElement.WriteTo(writer);
        }
        catch (JsonException)
        {
            writer.WriteStringValue(raw);
        }
    }
}
