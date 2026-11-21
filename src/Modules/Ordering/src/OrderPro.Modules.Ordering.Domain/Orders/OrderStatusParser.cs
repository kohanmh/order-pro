using System.Globalization;

namespace OrderPro.Modules.Ordering.Domain.Orders;

public static class OrderStatusParser
{
    public static bool TryParse(string? value, out OrderStatus status)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            status = default;
            return false;
        }

        string trimmed = value.Trim();
        if (int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out int numeric)
            && Enum.IsDefined(typeof(OrderStatus), numeric))
        {
            status = (OrderStatus)numeric;
            return true;
        }

        if (Enum.TryParse(trimmed, true, out status))
        {
            return true;
        }

        string compact = trimmed.Replace("_", "", StringComparison.Ordinal).Replace("-", "", StringComparison.Ordinal);
        if (Enum.TryParse(compact, true, out status))
        {
            return true;
        }

        foreach (OrderStatus candidate in Enum.GetValues<OrderStatus>())
        {
            if (string.Equals(OrderStatusDisplay.ToFa(candidate), trimmed, StringComparison.Ordinal))
            {
                status = candidate;
                return true;
            }
        }

        status = default;
        return false;
    }

    public static string ToWire(OrderStatus status) => OrderStatusDisplay.ToFa(status);

    public static string ToWire(int status) => OrderStatusDisplay.ToFa(status);
}
