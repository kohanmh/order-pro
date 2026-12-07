using System.Globalization;

namespace OrderPro.Modules.Engagement.Domain.Discounts;

public static class DiscountQuantityText
{
    public static bool TryParse(string? text, bool carton, out decimal? value)
    {
        value = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return true;
        }

        string normalized = new(text.Trim().Select(c => c switch
        {
            >= '\u06F0' and <= '\u06F9' => (char)('0' + c - '\u06F0'),
            >= '\u0660' and <= '\u0669' => (char)('0' + c - '\u0660'),
            '\u066B' => '.',
            _ => c
        }).ToArray());
        if (normalized.Length == 0 || normalized.Any(c => c is not (>= '0' and <= '9' or '.'))
            || normalized.Count(c => c == '.') > 1
            || !decimal.TryParse(normalized, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal parsed)
            || parsed >= 1_000_000_000_000m || decimal.Round(parsed, 6) != parsed)
        {
            return false;
        }

        int dot = normalized.IndexOf('.');
        int digits = dot < 0 ? 0 : normalized.Length - dot - 1;
        if (carton && digits < 2 || !carton && (digits != 0 || parsed > int.MaxValue) || digits > 6)
        {
            return false;
        }

        value = parsed;
        return true;
    }
}
