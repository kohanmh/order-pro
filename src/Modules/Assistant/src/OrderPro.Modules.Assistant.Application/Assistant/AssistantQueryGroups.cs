namespace OrderPro.Modules.Assistant.Application.Assistant;

/// <summary>
/// Splits a free-text shopping request into independent catalog search groups
/// (e.g. «رب، روغن و شامپو گیاهی» → three groups). Explicit brand/type phrases stay with the group.
/// </summary>
internal static class AssistantQueryGroups
{
    private static readonly char[] Separators = [',', '،', ';', '؛', '\n'];

    internal static IReadOnlyList<string> Split(string? query, IEnumerable<string>? explicitQueries = null)
    {
        List<string> groups = [];
        if (explicitQueries is not null)
        {
            foreach (string item in explicitQueries)
            {
                string trimmed = Normalize(item);
                if (trimmed.Length > 0)
                {
                    groups.Add(trimmed);
                }
            }
        }

        if (groups.Count > 0)
        {
            return Deduplicate(groups);
        }

        string text = Normalize(query);
        if (text.Length == 0)
        {
            return [];
        }

        foreach (string part in text.Split(Separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            foreach (string andPart in SplitOnAnd(part))
            {
                string normalized = Normalize(andPart);
                if (normalized.Length > 0)
                {
                    groups.Add(normalized);
                }
            }
        }

        return Deduplicate(groups.Count > 0 ? groups : [text]);
    }

    private static List<string> SplitOnAnd(string value)
    {
        // Persian/English conjunctions used as list separators, not inside product names.
        string[] markers = [" و ", " و", "and "];
        List<string> parts = [value];
        foreach (string marker in markers)
        {
            var next = new List<string>();
            foreach (string part in parts)
            {
                int index = part.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
                if (index <= 0)
                {
                    next.Add(part);
                    continue;
                }

                // Only split when both sides look like short shopping phrases (avoid "شامپو گیاهی و کودک").
                string left = part[..index].Trim();
                string right = part[(index + marker.Length)..].Trim();
                if (left.Length is > 0 and <= 40 && right.Length is > 0 and <= 40
                    && !LooksLikeSingleCompoundName(left, right))
                {
                    next.Add(left);
                    next.Add(right);
                }
                else
                {
                    next.Add(part);
                }
            }

            parts = next;
        }

        return parts;
    }

    private static bool LooksLikeSingleCompoundName(string left, string right)
    {
        // «دو کارتن رب و سه باکس نوشابه» are independent lines, not one compound name.
        if (StartsWithQuantityPhrase(left) && StartsWithQuantityPhrase(right))
        {
            return false;
        }

        int leftWords = left.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;
        int rightWords = right.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;
        if (rightWords == 1 && leftWords >= 2 && !StartsWithQuantityPhrase(left))
        {
            return true;
        }

        return leftWords >= 3 || rightWords >= 3;
    }

    private static bool StartsWithQuantityPhrase(string value)
    {
        ReadOnlySpan<char> span = value.AsSpan().TrimStart();
        if (span.Length == 0)
        {
            return false;
        }

        if (char.IsDigit(span[0]) || span[0] is >= '\u06F0' and <= '\u06F9' or >= '\u0660' and <= '\u0669')
        {
            return true;
        }

        string[] words = ["یک", "یکی", "دو", "سه", "چهار", "پنج", "شش", "هفت", "هشت", "نه", "ده"];
        foreach (string word in words)
        {
            if (span.StartsWith(word, StringComparison.Ordinal)
                && (span.Length == word.Length || char.IsWhiteSpace(span[word.Length])))
            {
                return true;
            }
        }

        return false;
    }

    private static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        return value.Trim()
            .Replace('\u064A', '\u06CC')
            .Replace('\u0643', '\u06A9')
            .Replace('\u200C', ' ');
    }

    private static List<string> Deduplicate(IReadOnlyList<string> groups)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<string>();
        foreach (string group in groups)
        {
            if (seen.Add(group))
            {
                result.Add(group);
            }
        }

        return result;
    }
}
