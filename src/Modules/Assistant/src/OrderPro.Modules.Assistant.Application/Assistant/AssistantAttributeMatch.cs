using System.Globalization;
using System.Text.RegularExpressions;

namespace OrderPro.Modules.Assistant.Application.Assistant;

/// <summary>
/// Explicit brand, type, or weight stated by the customer. A strong match outranks popularity.
/// </summary>
internal static partial class AssistantAttributeMatch
{
    private static readonly string[] TypeTokens =
    [
        "مایع", "جامد", "پودر", "حبه", "گرانول", "کرم", "اسپری"
    ];

    internal static bool ConflictsWithRequest(string? name, string? brand, string query)
    {
        string haystack = $"{name} {brand}".Trim();
        if (string.IsNullOrWhiteSpace(query) || haystack.Length == 0)
        {
            return false;
        }

        if (query.Contains("مایع", StringComparison.Ordinal)
            && haystack.Contains("جامد", StringComparison.Ordinal)
            && !haystack.Contains("مایع", StringComparison.Ordinal))
        {
            return true;
        }

        if (query.Contains("جامد", StringComparison.Ordinal)
            && haystack.Contains("مایع", StringComparison.Ordinal)
            && !haystack.Contains("جامد", StringComparison.Ordinal))
        {
            return true;
        }

        return query.Contains("شامپو", StringComparison.Ordinal)
            && !haystack.Contains("شامپو", StringComparison.Ordinal);
    }

    internal static double Score(string? name, string? brand, string group, string brandFilter)
    {
        string haystack = $"{name} {brand}".Trim();
        if (haystack.Length == 0)
        {
            return 0d;
        }

        double score = 0d;
        if (!string.IsNullOrWhiteSpace(brandFilter)
            && !string.IsNullOrWhiteSpace(brand)
            && brand.Contains(brandFilter.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            score += 0.85d;
        }

        if (SharesWeight(group, haystack) || SharesType(group, haystack))
        {
            score = Math.Max(score, 0.9d);
        }

        if (!string.IsNullOrWhiteSpace(group)
            && haystack.Contains(group.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            score += 0.35d;
        }
        else if (!string.IsNullOrWhiteSpace(group))
        {
            foreach (string token in group.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (token.Length < 2)
                {
                    continue;
                }

                if (haystack.Contains(token, StringComparison.OrdinalIgnoreCase))
                {
                    score += 0.15d;
                }
            }
        }

        return score > 1d ? 1d : score;
    }

    private static bool SharesType(string group, string haystack)
    {
        if (string.IsNullOrWhiteSpace(group))
        {
            return false;
        }

        foreach (string token in TypeTokens)
        {
            if (group.Contains(token, StringComparison.Ordinal)
                && haystack.Contains(token, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static bool SharesWeight(string group, string haystack)
    {
        HashSet<string> requested = ReadWeights(group);
        if (requested.Count == 0)
        {
            return false;
        }

        HashSet<string> named = ReadWeights(haystack);
        foreach (string weight in requested)
        {
            if (named.Contains(weight))
            {
                return true;
            }
        }

        return false;
    }

    private static HashSet<string> ReadWeights(string text)
    {
        var found = new HashSet<string>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(text))
        {
            return found;
        }

        foreach (Match match in WeightRegex().Matches(text))
        {
            string number = ToLatin(match.Groups["n"].Value).Replace(',', '.');
            if (!decimal.TryParse(number, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal amount))
            {
                continue;
            }

            string unit = NormalizeUnit(match.Groups["u"].Value);
            found.Add(amount.ToString("0.###", CultureInfo.InvariantCulture) + unit);
        }

        return found;
    }

    private static string NormalizeUnit(string raw)
    {
        string value = raw.Replace(" ", string.Empty, StringComparison.Ordinal).Trim().ToLowerInvariant();
        if (value is "گرم" or "g" or "gr")
        {
            return "g";
        }

        if (value is "کیلو" or "کیلوگرم" or "kg")
        {
            return "kg";
        }

        if (value is "لیتر" or "l")
        {
            return "l";
        }

        return "ml";
    }

    private static string ToLatin(string raw)
    {
        char[] chars = raw.ToCharArray();
        for (int i = 0; i < chars.Length; i++)
        {
            chars[i] = chars[i] switch
            {
                >= '\u06F0' and <= '\u06F9' => (char)('0' + (chars[i] - '\u06F0')),
                >= '\u0660' and <= '\u0669' => (char)('0' + (chars[i] - '\u0660')),
                _ => chars[i]
            };
        }

        return new string(chars);
    }

    [GeneratedRegex(
        @"(?<n>\d+(?:[.,]\d+)?|[\u06F0-\u06F9]+(?:[.,][\u06F0-\u06F9]+)?)\s*(?<u>گرم|کیلوگرم|کیلو|میلی\s*لیتر|میلی|لیتر|ml|kg|g)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled)]
    private static partial Regex WeightRegex();
}
