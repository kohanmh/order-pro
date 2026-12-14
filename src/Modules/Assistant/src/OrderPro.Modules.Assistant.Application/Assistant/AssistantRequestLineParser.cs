using System.Globalization;
using System.Text.RegularExpressions;

namespace OrderPro.Modules.Assistant.Application.Assistant;

/// <summary>
/// Parses one shopping phrase into query + optional quantity/unit
/// (e.g. «دو کارتن رب تبرک» → query=رب تبرک, amount=2, unit=carton).
/// </summary>
internal sealed record AssistantParsedRequestLine(
    string Query,
    decimal? Amount,
    AssistantQuantityUnit? Unit,
    string Raw);

internal static partial class AssistantRequestLineParser
{
    private static readonly Dictionary<string, int> PersianNumbers = new(StringComparer.Ordinal)
    {
        ["صفر"] = 0,
        ["یک"] = 1,
        ["یکی"] = 1,
        ["دو"] = 2,
        ["سه"] = 3,
        ["چهار"] = 4,
        ["پنج"] = 5,
        ["شش"] = 6,
        ["هفت"] = 7,
        ["هشت"] = 8,
        ["نه"] = 9,
        ["ده"] = 10,
        ["یازده"] = 11,
        ["دوازده"] = 12,
        ["بیست"] = 20,
        ["سی"] = 30
    };

    internal static IReadOnlyList<AssistantParsedRequestLine> ParseGroups(
        string? query,
        IEnumerable<string>? explicitQueries = null)
    {
        IReadOnlyList<string> groups = AssistantQueryGroups.Split(query, explicitQueries);
        return [.. groups.Select(ParseOne)];
    }

    internal static AssistantParsedRequestLine ParseOne(string raw)
    {
        string text = (raw ?? string.Empty).Trim();
        if (text.Length == 0)
        {
            return new AssistantParsedRequestLine(string.Empty, null, null, text);
        }

        Match match = LeadingQuantityRegex().Match(text);
        if (!match.Success)
        {
            return new AssistantParsedRequestLine(text, null, null, text);
        }

        string amountRaw = match.Groups["amount"].Value.Trim();
        string unitRaw = match.Groups["unit"].Value.Trim();
        string remainder = text[match.Length..].Trim();
        if (remainder.Length == 0)
        {
            return new AssistantParsedRequestLine(text, null, null, text);
        }

        if (!TryParseAmount(amountRaw, out decimal amount)
            || !AssistantCartQuantity.TryParseUnit(unitRaw, out AssistantQuantityUnit unit))
        {
            return new AssistantParsedRequestLine(text, null, null, text);
        }

        return new AssistantParsedRequestLine(remainder, amount, unit, text);
    }

    private static bool TryParseAmount(string raw, out decimal amount)
    {
        if (PersianNumbers.TryGetValue(raw, out int word))
        {
            amount = word;
            return word > 0;
        }

        string digits = raw
            .Replace('\u0660', '0').Replace('\u0661', '1').Replace('\u0662', '2').Replace('\u0663', '3')
            .Replace('\u0664', '4').Replace('\u0665', '5').Replace('\u0666', '6').Replace('\u0667', '7')
            .Replace('\u0668', '8').Replace('\u0669', '9')
            .Replace('\u06F0', '0').Replace('\u06F1', '1').Replace('\u06F2', '2').Replace('\u06F3', '3')
            .Replace('\u06F4', '4').Replace('\u06F5', '5').Replace('\u06F6', '6').Replace('\u06F7', '7')
            .Replace('\u06F8', '8').Replace('\u06F9', '9');

        return decimal.TryParse(digits, NumberStyles.Integer, CultureInfo.InvariantCulture, out amount)
            && amount > 0;
    }

    [GeneratedRegex(
        @"^(?<amount>\d+|[\u06F0-\u06F9]+|[\u0660-\u0669]+|یک|یکی|دو|سه|چهار|پنج|شش|هفت|هشت|نه|ده|یازده|دوازده|بیست|سی)\s*(?<unit>کارتن|کارتن‌ها|کارتنها|باکس|بسته|بسته‌ها|قوطی|قوطی‌ها|قوطیها|عدد|عددها|carton|cartons|box|boxes|can|cans|package|packages|piece|pieces|ctn|pcs)\s+",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled)]
    private static partial Regex LeadingQuantityRegex();
}
