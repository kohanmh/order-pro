using System.Globalization;
using System.Text;

namespace OrderPro.BuildingBlocks.Domain;

public static class PersianSearchText
{
    public static string NormalizeCollapsed(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var result = new StringBuilder(value.Length);
        foreach (char source in value.Normalize(NormalizationForm.FormC))
        {
            if (IsIgnored(source))
            {
                continue;
            }

            result.Append(Map(source));
        }

        return result.ToString().ToLowerInvariant();
    }

    public static (string Source, string Target) GetCharacterTranslations()
    {
        var source = new StringBuilder();
        var target = new StringBuilder();
        for (int codePoint = 1; codePoint <= char.MaxValue; codePoint++)
        {
            char character = (char)codePoint;
            char replacement = IsIgnored(character) ? ' ' : Map(character);
            if (replacement != character)
            {
                source.Append(character);
                target.Append(replacement);
            }
        }

        return (source.ToString(), target.ToString());
    }

    private static bool IsIgnored(char value) =>
        CharUnicodeInfo.GetUnicodeCategory(value) is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark
        || value is '\u0640' or '\u200C' or '\u200D' or '\u0621'
        || char.IsWhiteSpace(value);

    private static char Map(char value) => value switch
    {
        'ي' or 'ى' or 'ﻯ' or 'ﻱ' or 'ئ' => 'ی',
        'ك' or 'ﻙ' or 'ﻚ' => 'ک',
        'أ' or 'إ' or 'آ' or 'ٱ' or 'ﺍ' or 'ﺎ' => 'ا',
        'ة' or 'ۀ' => 'ه',
        'ؤ' => 'و',
        '۰' or '٠' => '0',
        '۱' or '١' => '1',
        '۲' or '٢' => '2',
        '۳' or '٣' => '3',
        '۴' or '٤' => '4',
        '۵' or '٥' => '5',
        '۶' or '٦' => '6',
        '۷' or '٧' => '7',
        '۸' or '٨' => '8',
        '۹' or '٩' => '9',
        '٬' or '،' => ',',
        '؛' => ';',
        '٪' => '%',
        _ => value,
    };
}
