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
        if (Enum.TryParse(trimmed, true, out status))
        {
            return true;
        }

        string compact = trimmed.Replace("_", "", StringComparison.Ordinal).Replace("-", "", StringComparison.Ordinal);
        return Enum.TryParse(compact, true, out status);
    }
}
