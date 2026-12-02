using System.Globalization;

namespace OrderPro.Modules.Ordering.Domain.Orders;

public static class OrderStatusDisplay
{
    public static string ToEn(OrderStatus status) => status.ToString();

    public static string ToEn(int status) =>
        Enum.IsDefined(typeof(OrderStatus), status)
            ? ToEn((OrderStatus)status)
            : status.ToString(CultureInfo.InvariantCulture);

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
