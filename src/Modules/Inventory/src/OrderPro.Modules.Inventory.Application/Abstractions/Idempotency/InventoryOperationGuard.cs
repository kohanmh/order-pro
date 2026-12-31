namespace OrderPro.Modules.Inventory.Application.Abstractions.Idempotency;

internal static class RowVersionParser
{
    public static Result<byte[]> Parse(string rowVersion)
    {
        try
        {
            return Convert.FromBase64String(rowVersion);
        }
        catch (FormatException)
        {
            return Result.Failure<byte[]>(InventoryErrors.InvalidRowVersion);
        }
    }
}

internal static class InventoryLimit
{
    public static int Clamp(int? limit, int fallback = 100, int max = 250)
    {
        int value = limit ?? fallback;
        return Math.Clamp(value, 1, max);
    }
}