using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Inventory.Domain;

internal static class InventoryText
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
}

internal static class InventoryQuantity
{
    public static decimal Money(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    public static Result<decimal> Positive(decimal value, Error error)
    {
        if (value <= 0 || value > 9_999_999_999.99m)
        {
            return Result.Failure<decimal>(error);
        }

        return Money(value);
    }

    public static Result<decimal> NonNegative(decimal value, Error error)
    {
        if (value < 0)
        {
            return Result.Failure<decimal>(error);
        }

        return Money(value);
    }
}
