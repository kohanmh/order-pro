using DriverLiabilityReasonValue = OrderPro.Modules.Ordering.Domain.DriverLiabilities.DriverLiabilityReason;
using ReturnItemConditionValue = OrderPro.Modules.Ordering.Domain.ReturnItems.ReturnItemCondition;
using OrderPro.Modules.Ordering.Domain.DeliveryAssignments;
using OrderPro.Modules.Ordering.Domain.DeliveryRoutes;
using OrderPro.Modules.Ordering.Domain.DriverLiabilities;
using OrderPro.Modules.Ordering.Domain.OrderExceptions;
using OrderPro.Modules.Ordering.Domain.ProductSubstitutions;
using OrderPro.Modules.Ordering.Domain.RouteStops;
using OrderPro.Modules.Ordering.Domain.Shipments;
using OrderPro.Modules.Ordering.Domain.VendorOrders;
using System.Globalization;

namespace OrderPro.Modules.Ordering.Domain;

/// <summary>
/// Persian labels for Ordering status values returned on the wire.
/// Numeric / enum values remain the source of truth for persistence and filters.
/// </summary>
public static class OrderingStatusDisplay
{
    public static string VendorOrder(VendorOrderStatus status) =>
        status switch
        {
            VendorOrderStatus.Pending => "در انتظار",
            VendorOrderStatus.Approved => "تایید شده",
            VendorOrderStatus.Processing => "در حال پردازش",
            VendorOrderStatus.Shipped => "ارسال شده",
            VendorOrderStatus.Delivered => "تحویل شده",
            VendorOrderStatus.Cancelled => "لغو شده",
            VendorOrderStatus.Rejected => "رد شده",
            _ => status.ToString()
        };

    public static string VendorOrder(string? status) =>
        Enum.TryParse(status, true, out VendorOrderStatus parsed) ? VendorOrder(parsed) : status?.Trim() ?? string.Empty;

    public static string Shipment(ShipmentStatus status) =>
        status switch
        {
            ShipmentStatus.Picking => "در حال جمع آوری",
            ShipmentStatus.Packed => "بسته بندی شده",
            ShipmentStatus.Shipped => "ارسال شده",
            ShipmentStatus.Partial => "ناقص",
            ShipmentStatus.Delivered => "تحویل شده",
            ShipmentStatus.Cancelled => "لغو شده",
            _ => status.ToString()
        };

    public static string Shipment(string? status) =>
        Enum.TryParse(status, true, out ShipmentStatus parsed) ? Shipment(parsed) : status?.Trim() ?? string.Empty;

    public static string Substitution(SubstitutionStatus status) =>
        status switch
        {
            SubstitutionStatus.Proposed => "پیشنهاد شده",
            SubstitutionStatus.Accepted => "پذیرفته شده",
            SubstitutionStatus.Rejected => "رد شده",
            _ => status.ToString()
        };

    public static string Substitution(string? status) =>
        Enum.TryParse(status, true, out SubstitutionStatus parsed) ? Substitution(parsed) : status?.Trim() ?? string.Empty;

    public static string OrderException(OrderExceptionStatus status) =>
        status switch
        {
            OrderExceptionStatus.Open => "باز",
            OrderExceptionStatus.Resolved => "حل شده",
            _ => status.ToString()
        };

    public static string OrderException(string? status) =>
        Enum.TryParse(status, true, out OrderExceptionStatus parsed) ? OrderException(parsed) : status?.Trim() ?? string.Empty;

    public static string DeliveryRoute(DeliveryRouteStatus status) =>
        status switch
        {
            DeliveryRouteStatus.Planned => "برنامه ریزی شده",
            DeliveryRouteStatus.Dispatched => "اعزام شده",
            DeliveryRouteStatus.Completed => "تکمیل شده",
            DeliveryRouteStatus.Cancelled => "لغو شده",
            _ => status.ToString()
        };

    public static string DeliveryRoute(string? status) =>
        Enum.TryParse(status, true, out DeliveryRouteStatus parsed) ? DeliveryRoute(parsed) : status?.Trim() ?? string.Empty;

    public static string RouteStop(RouteStopStatus status) =>
        status switch
        {
            RouteStopStatus.Pending => "در انتظار",
            RouteStopStatus.Delivered => "تحویل شده",
            RouteStopStatus.Failed => "ناموفق",
            _ => status.ToString()
        };

    public static string RouteStop(string? status) =>
        Enum.TryParse(status, true, out RouteStopStatus parsed) ? RouteStop(parsed) : status?.Trim() ?? string.Empty;

    public static string Delivery(DeliveryStatus status) =>
        status switch
        {
            DeliveryStatus.Assigned => "اختصاص یافته",
            DeliveryStatus.Accepted => "پذیرفته شده",
            DeliveryStatus.Started => "شروع شده",
            DeliveryStatus.Delivered => "تحویل شده",
            DeliveryStatus.Failed => "ناموفق",
            _ => status.ToString()
        };

    public static string Delivery(string? status) =>
        Enum.TryParse(status, true, out DeliveryStatus parsed) ? Delivery(parsed) : status?.Trim() ?? string.Empty;

    public static string DriverLiability(DriverLiabilityStatus status) =>
        status switch
        {
            DriverLiabilityStatus.Open => "باز",
            DriverLiabilityStatus.Settled => "تسویه شده",
            DriverLiabilityStatus.Waived => "بخشیده شده",
            _ => status.ToString()
        };

    public static string DriverLiability(string? status) =>
        Enum.TryParse(status, true, out DriverLiabilityStatus parsed) ? DriverLiability(parsed) : status?.Trim() ?? string.Empty;

    public static string DriverLiabilityReason(DriverLiabilityReasonValue reason) =>
        reason switch
        {
            DriverLiabilityReasonValue.Damaged => "آسیب دیده",
            DriverLiabilityReasonValue.Missing => "مفقود",
            _ => reason.ToString()
        };

    public static string DriverLiabilityReason(string? reason) =>
        Enum.TryParse(reason, true, out DriverLiabilityReasonValue parsed)
            ? DriverLiabilityReason(parsed)
            : reason?.Trim() ?? string.Empty;

    public static string ReturnRequest(string? status) =>
        status?.Trim().ToLowerInvariant() switch
        {
            "requested" => "درخواست شده",
            "approved" => "تایید شده",
            "rejected" => "رد شده",
            "received" => "دریافت شده",
            "refund_requested" => "درخواست استرداد",
            _ => status?.Trim() ?? string.Empty
        };

    public static string ReturnItemCondition(ReturnItemConditionValue condition) =>
        condition switch
        {
            ReturnItemConditionValue.Sellable => "قابل فروش",
            ReturnItemConditionValue.Damaged => "آسیب دیده",
            ReturnItemConditionValue.Expired => "منقضی",
            _ => condition.ToString()
        };

    public static string Checkout(string? status) =>
        status?.Trim() switch
        {
            "Submitted" => "ثبت شده",
            "PendingReservation" => "در انتظار رزرو",
            "PendingDiscountCommit" => "در انتظار ثبت نهایی تخفیف",
            _ => status?.Trim() ?? string.Empty
        };

    public static string UnknownNumeric(int status) => status.ToString(CultureInfo.InvariantCulture);

    public static string[] OrderExceptionStatusesMatching(string search) =>
        Matching(search, Enum.GetValues<OrderExceptionStatus>().Select(status => (status.ToString(), OrderException(status))));

    public static string[] RouteStopStatusesMatching(string search) =>
        Matching(search, Enum.GetValues<RouteStopStatus>().Select(status => (status.ToString(), RouteStop(status))));

    public static string[] SubstitutionStatusesMatching(string search) =>
        Matching(search, Enum.GetValues<SubstitutionStatus>().Select(status => (status.ToString(), Substitution(status))));

    public static string[] ShipmentStatusesMatching(string search) =>
        Matching(search, Enum.GetValues<ShipmentStatus>().Select(status => (status.ToString(), Shipment(status))));

    public static string[] VendorOrderStatusesMatching(string search) =>
        Matching(search, Enum.GetValues<VendorOrderStatus>().Select(status => (status.ToString(), VendorOrder(status))));

    public static string[] DeliveryStatusesMatching(string search) =>
        Matching(search, Enum.GetValues<DeliveryStatus>().Select(status => (status.ToString(), Delivery(status))));

    public static string[] DriverLiabilityStatusesMatching(string search) =>
        Matching(search, Enum.GetValues<DriverLiabilityStatus>().Select(status => (status.ToString(), DriverLiability(status))));

    public static string[] DriverLiabilityReasonsMatching(string search) =>
        Matching(search, Enum.GetValues<DriverLiabilityReasonValue>().Select(reason => (reason.ToString(), DriverLiabilityReason(reason))));

    public static string[] ReturnRequestStatusesMatching(string search) =>
        Matching(
            search,
            [
                ("requested", ReturnRequest("requested")),
                ("approved", ReturnRequest("approved")),
                ("rejected", ReturnRequest("rejected")),
                ("received", ReturnRequest("received")),
                ("refund_requested", ReturnRequest("refund_requested"))
            ]);

    private static string[] Matching(string search, IEnumerable<(string Stored, string Display)> labels)
    {
        if (string.IsNullOrWhiteSpace(search))
        {
            return [];
        }

        return
        [
            .. labels
                .Where(label =>
                    label.Display.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || label.Stored.Contains(search, StringComparison.OrdinalIgnoreCase))
                .Select(label => label.Stored)
                .Distinct(StringComparer.OrdinalIgnoreCase)
        ];
    }
}
