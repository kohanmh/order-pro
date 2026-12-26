using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Journeys;

internal static class JourneyTriggerLabels
{
    public static string ToPersian(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        return Enum.TryParse(value.Trim(), ignoreCase: true, out JourneyTriggerType type)
            ? Label(type)
            : value.Trim();
    }

    private static string Label(JourneyTriggerType type) =>
        type switch
        {
            JourneyTriggerType.AbandonedCart => "سبد رهاشده",
            JourneyTriggerType.RepeatPurchase => "خرید تکراری",
            JourneyTriggerType.Winback => "بازگرداندن مشتری",
            JourneyTriggerType.SegmentEnter => "ورود به سگمنت",
            JourneyTriggerType.Onboarding => "آشنایی اولیه",
            JourneyTriggerType.Vip => "مشتریان ویژه",
            _ => type.ToString()
        };

    public static string[] TypesMatching(string term) =>
        [
            .. Enum.GetNames<JourneyTriggerType>().Where(name =>
                name.Contains(term, StringComparison.OrdinalIgnoreCase)
                || ToPersian(name).Contains(term, StringComparison.OrdinalIgnoreCase))
        ];
}
