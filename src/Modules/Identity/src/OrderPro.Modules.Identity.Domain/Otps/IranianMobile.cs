using System.Globalization;
using System.Text;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Identity.Domain.Otps;

public static class IranianMobile
{
    public static Result<string> Normalize(string? value)
    {
        string text = Translate(value ?? string.Empty).Trim();
        text = text.Replace(" ", string.Empty, StringComparison.Ordinal)
            .Replace("-", string.Empty, StringComparison.Ordinal)
            .Replace("(", string.Empty, StringComparison.Ordinal)
            .Replace(")", string.Empty, StringComparison.Ordinal);

        if (text.StartsWith("+98", StringComparison.Ordinal))
        {
            text = string.Concat("0", text.AsSpan(3));
        }
        else if (text.StartsWith("0098", StringComparison.Ordinal))
        {
            text = string.Concat("0", text.AsSpan(4));
        }
        else if (text.StartsWith("98", StringComparison.Ordinal) && text.Length == 12)
        {
            text = string.Concat("0", text.AsSpan(2));
        }

        if (text.Length != 11 || !text.StartsWith("09", StringComparison.Ordinal) || !IsDigits(text))
        {
            return Result.Failure<string>(OtpErrors.MobileInvalid);
        }

        return text;
    }

    private static bool IsDigits(string text)
    {
        foreach (char character in text)
        {
            if (!char.IsAsciiDigit(character))
            {
                return false;
            }
        }

        return true;
    }

    private static string Translate(string value)
    {
        var builder = new StringBuilder(value.Length);
        foreach (char character in value)
        {
            builder.Append(character switch
            {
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
                _ => character
            });
        }

        return builder.ToString();
    }
}

public static class OtpCodeGenerator
{
    public static string Create(int length)
    {
        int digits = length is < 4 or > 8 ? 6 : length;
        int min = (int)Math.Pow(10, digits - 1);
        int value = min + System.Security.Cryptography.RandomNumberGenerator.GetInt32((int)Math.Pow(10, digits) - min);
        return value.ToString(CultureInfo.InvariantCulture);
    }
}
