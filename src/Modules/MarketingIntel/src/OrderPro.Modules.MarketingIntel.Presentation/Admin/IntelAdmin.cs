using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Presentation.Admin;

internal static class IntelAdmin
{
    public static bool TryChannel(string? value, out IntelChannel channel) =>
        Enum.TryParse(value, ignoreCase: true, out channel);

    public static bool TryScope(string? value, out KillScope scope)
    {
        if (string.Equals(value, "push", StringComparison.OrdinalIgnoreCase))
        {
            scope = KillScope.Push;
            return true;
        }

        return Enum.TryParse(value, ignoreCase: true, out scope);
    }
}
