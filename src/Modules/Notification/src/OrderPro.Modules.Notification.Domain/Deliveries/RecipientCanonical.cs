using System.Globalization;
using System.Text;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Notification.Domain.Deliveries;

public static class RecipientCanonical
{
    public static Result<string> Mobile(string? value)
    {
        string digits = LatinDigits(value);
        if (digits.StartsWith("0098", StringComparison.Ordinal))
        {
            digits = "0" + digits[4..];
        }
        else if (digits.StartsWith("98", StringComparison.Ordinal) && digits.Length > 10)
        {
            digits = "0" + digits[2..];
        }

        if (digits.Length == 10 && digits.StartsWith('9'))
        {
            digits = "0" + digits;
        }

        return digits.Length is >= 10 and <= 15
            ? digits
            : Result.Failure<string>(NotificationErrors.InvalidPayload);
    }

    public static Result<string> Email(string? value)
    {
        string trimmed = (value ?? string.Empty).Trim().ToLowerInvariant();
        return trimmed.Length is > 2 and <= 254 && trimmed.Contains('@', StringComparison.Ordinal)
            ? trimmed
            : Result.Failure<string>(NotificationErrors.InvalidPayload);
    }

    private static string LatinDigits(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(value.Length);
        foreach (char character in value.Trim())
        {
            if (char.GetUnicodeCategory(character) == UnicodeCategory.DecimalDigitNumber)
            {
                builder.Append(char.GetNumericValue(character).ToString("0", CultureInfo.InvariantCulture));
            }
        }

        return builder.ToString();
    }
}
