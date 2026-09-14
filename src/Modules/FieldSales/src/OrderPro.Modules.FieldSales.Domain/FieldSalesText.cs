using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.Domain;

internal static class FieldSalesText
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
}
