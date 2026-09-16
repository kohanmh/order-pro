using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Domain;

namespace OrderPro.Modules.FieldSales.Application.Abstractions.Concurrency;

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
            return Result.Failure<byte[]>(FieldSalesErrors.InvalidRowVersion);
        }
    }
}

internal static class FieldSalesLimit
{
    public static int Clamp(int? limit, int fallback, int max)
    {
        int value = limit ?? fallback;
        return Math.Clamp(value, 1, max);
    }
}
