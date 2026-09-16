using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Domain;

namespace OrderPro.Modules.Finance.Application.Abstractions.Concurrency;

internal static class RowVersionParser
{
    public static Result<byte[]> Parse(string rowVersion)
    {
        try
        {
            byte[] bytes = Convert.FromBase64String(rowVersion);
            return bytes.Length == 8
                ? bytes
                : Result.Failure<byte[]>(FinanceErrors.InvalidRowVersion);
        }
        catch (FormatException)
        {
            return Result.Failure<byte[]>(FinanceErrors.InvalidRowVersion);
        }
    }
}

internal static class FinanceLimit
{
    public static int Clamp(int? limit)
    {
        int value = limit ?? 50;
        return Math.Clamp(value, 1, 200);
    }

    public static Guid Cursor(string? value) => Guid.TryParse(value, out Guid id) ? id : Guid.Empty;
}

internal static class FinancePage
{
    public static FinancePageResponse<T> Create<T>(List<T> rows, int limit, Func<T, Guid> id)
    {
        bool more = rows.Count > limit;
        if (more)
        {
            rows.RemoveAt(rows.Count - 1);
        }

        return new FinancePageResponse<T>(
            rows,
            rows.Count == 0 ? null : id(rows[^1]).ToString("D"),
            more);
    }
}

public sealed record FinancePageResponse<T>(IReadOnlyList<T> Items, string? NextCursor, bool HasMore);
