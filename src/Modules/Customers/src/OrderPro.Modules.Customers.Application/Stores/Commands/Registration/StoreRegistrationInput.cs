using System.Text;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Stores.Commands.Registration;

internal static class StoreRegistrationInput
{
    public static string NormalizeDigits(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var digits = new StringBuilder(value.Length);
        foreach (char source in value)
        {
            string mapped = PersianSearchText.NormalizeCollapsed(source.ToString());
            foreach (char character in mapped)
            {
                if (char.IsAsciiDigit(character))
                {
                    digits.Append(character);
                }
            }
        }

        return digits.ToString();
    }

    public static string? NormalizeRoleCode(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var normalized = new StringBuilder(value.Length);
        foreach (char source in value.Trim())
        {
            string mapped = PersianSearchText.NormalizeCollapsed(source.ToString());
            if (mapped.Length > 0)
            {
                normalized.Append(mapped);
            }
        }

        string result = normalized.ToString();
        return result.Length == 0 ? null : result;
    }

    public static string NormalizePhone(string? value) => NormalizeDigits(value);

    public static string? NormalizeFax(string? value)
    {
        string digits = NormalizeDigits(value);
        return digits.Length == 0 ? null : digits;
    }
}
