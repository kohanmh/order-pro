using System.Globalization;

namespace OrderPro.Modules.Assistant.Application.Assistant;

internal static class AssistantCartAddSummary
{
    internal static string Format(int added, int skipped)
    {
        int addedCount = Math.Max(0, added);
        int skippedCount = Math.Max(0, skipped);
        int total = addedCount + skippedCount;
        if (total == 0)
        {
            return "کالایی برای افزودن نماند.";
        }

        string text = $"از {Digits(total)} کالا {Digits(addedCount)} اضافه شد";
        if (skippedCount > 0)
        {
            text += $" و {Digits(skippedCount)} اضافه نشد";
        }

        return text + ".";
    }

    private static string Digits(int value)
    {
        char[] chars = value.ToString(CultureInfo.InvariantCulture).ToCharArray();
        for (int i = 0; i < chars.Length; i++)
        {
            if (chars[i] is >= '0' and <= '9')
            {
                chars[i] = (char)('\u06F0' + (chars[i] - '0'));
            }
        }

        return new string(chars);
    }
}
