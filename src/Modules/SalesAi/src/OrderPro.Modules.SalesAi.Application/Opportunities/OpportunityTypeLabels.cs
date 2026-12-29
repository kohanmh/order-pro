using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Opportunities;

internal static class OpportunityTypeLabels
{
    public static string ToPersian(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        Result<OpportunityType> parsed = SalesOpportunityCommandSupport.ParseOpportunityType(
            value,
            OpportunityType.CrossSell);
        return parsed.IsSuccess ? Label(parsed.Value) : value.Trim();
    }

    public static string[] TypesMatching(string term) =>
        [
            .. Enum.GetNames<OpportunityType>().Where(name =>
                name.Contains(term, StringComparison.OrdinalIgnoreCase)
                || ToPersian(name).Contains(term, StringComparison.OrdinalIgnoreCase))
        ];

    private static string Label(OpportunityType type) =>
        type switch
        {
            OpportunityType.Replenish => "تکمیل موجودی مغازه",
            OpportunityType.AbandonedCart => "سبد رهاشده",
            OpportunityType.Winback => "بازگرداندن مشتری",
            OpportunityType.CrossSell => "مکمل\u200cفروشی",
            OpportunityType.UpsellPack => "ارتقای بسته/کارتن",
            OpportunityType.CreditAvailable => "اعتبار آزاد",
            OpportunityType.NewArrival => "کالای مرتبط جدید",
            _ => type.ToString()
        };
}
