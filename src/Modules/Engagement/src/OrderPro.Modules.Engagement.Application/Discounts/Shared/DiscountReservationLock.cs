namespace OrderPro.Modules.Engagement.Application.Discounts.Shared;

/// <summary>
/// Builds a stable application-lock set for one reservation. Independent
/// orders only share a lock when they mutate the same discount header.
/// </summary>
internal static class DiscountReservationLock
{
    internal const int TimeoutMilliseconds = 4000;

    internal static string Reservation(Guid orderId) =>
        $"engagement:reservation:{orderId:N}";

    internal static string Discount(Guid discountId) =>
        $"engagement:discount:{discountId:N}";

    internal static IReadOnlyList<string> Resources(
        Guid orderId,
        IEnumerable<Guid> discountIds)
    {
        var resources = new List<string> { Reservation(orderId) };
        resources.AddRange(
            discountIds
                .Where(id => id != Guid.Empty)
                .Distinct()
                .OrderBy(id => id)
                .Select(Discount));
        return resources;
    }

    internal static string ResourceType(string resource)
    {
        if (resource.StartsWith("engagement:reservation:", StringComparison.Ordinal))
        {
            return "reservation";
        }

        if (resource.StartsWith("engagement:discount:", StringComparison.Ordinal))
        {
            return "discount";
        }

        return "unknown";
    }

    internal static string Interpret(int resultCode) =>
        resultCode switch
        {
            0 => "GrantedImmediately",
            1 => "GrantedAfterWait",
            -1 => "Timeout",
            -2 => "Cancelled",
            -3 => "DeadlockVictim",
            _ => "ParameterOrExecutionError"
        };
}
