

namespace OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;

internal static class OrderingLimit
{
    public static int Clamp(int? limit, int fallback = 100, int max = 250)
    {
        int value = limit ?? fallback;
        return Math.Clamp(value < 1 ? fallback : value, 1, max);
    }
}
