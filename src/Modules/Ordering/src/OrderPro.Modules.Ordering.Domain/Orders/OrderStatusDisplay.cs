using OrderPro.Modules.Ordering.Domain;
using System.Globalization;

namespace OrderPro.Modules.Ordering.Domain.Orders;

/// <summary>
/// Persian labels for order status values returned by Get queries.
/// </summary>
public static class OrderStatusDisplay
{
    public static string ToFa(OrderStatus status) =>
        status switch
        {
            OrderStatus.Draft => "پیش نویس",
            OrderStatus.Pending => "در انتظار",
            OrderStatus.Approved => "تایید شده",
            OrderStatus.Processing => "در حال پردازش",
            OrderStatus.PartiallyShipped => "ارسال جزئی",
            OrderStatus.Shipped => "ارسال شده",
            OrderStatus.PartiallyDelivered => "تحویل جزئی",
            OrderStatus.Delivered => "تحویل شده",
            OrderStatus.Cancelled => "لغو شده",
            OrderStatus.Rejected => "رد شده",
            _ => status.ToString()
        };

    public static string ToFa(int status) =>
        Enum.IsDefined(typeof(OrderStatus), status)
            ? ToFa((OrderStatus)status)
            : status.ToString(CultureInfo.InvariantCulture);
}
