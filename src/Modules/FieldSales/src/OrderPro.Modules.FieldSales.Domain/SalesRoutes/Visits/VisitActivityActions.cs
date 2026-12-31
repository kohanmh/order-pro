namespace OrderPro.Modules.FieldSales.Domain.SalesRoutes;

public static class VisitActivityActions
{
    public const string VisitStarted = "visit_started";
    public const string VisitCheckedIn = "visit_checked_in";
    public const string StoreEntered = "store_entered";
    public const string AssistedOrderSubmitted = "assisted_order_submitted";
    public const string VisitCompleted = "visit_completed";

    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.Ordinal)
    {
        VisitStarted,
        VisitCheckedIn,
        StoreEntered,
        AssistedOrderSubmitted,
        VisitCompleted
    };
}
