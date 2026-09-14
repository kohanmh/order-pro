using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Finance.Domain;

internal static class FinanceText
{
    public static Result<string> Required(string? value, int max, Error error)
    {
        string text = (value ?? string.Empty).Trim();
        if (text.Length is 0 || text.Length > max)
        {
            return Result.Failure<string>(error);
        }

        return text;
    }

    public static Result<string> Optional(string? value, int max, Error error)
    {
        string text = (value ?? string.Empty).Trim();
        if (text.Length > max)
        {
            return Result.Failure<string>(error);
        }

        return text;
    }

    public static Result<string> Fingerprint(string? value, Error error)
    {
        string text = (value ?? string.Empty).Trim();
        if (text.Length != 64)
        {
            return Result.Failure<string>(error);
        }

        return text;
    }
}
