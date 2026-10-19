using OrderPro.Modules.SalesAi.Application.Opportunities;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.UnitTests;

public sealed class SalesOpportunityCommandSupportTests
{
    [Theory]
    [InlineData("CrossSell", OpportunityType.CrossSell)]
    [InlineData("cross_sell", OpportunityType.CrossSell)]
    [InlineData("Cross-Sell", OpportunityType.CrossSell)]
    [InlineData("Abandoned Cart", OpportunityType.AbandonedCart)]
    [InlineData("abandoned_cart", OpportunityType.AbandonedCart)]
    [InlineData("replenish", OpportunityType.Replenish)]
    [InlineData("StockCompletion", OpportunityType.Replenish)]
    [InlineData("upsell_pack", OpportunityType.UpsellPack)]
    [InlineData("credit_available", OpportunityType.CreditAvailable)]
    [InlineData("new_arrival", OpportunityType.NewArrival)]
    [InlineData("winback", OpportunityType.Winback)]
    public void ParseOpportunityType_accepts_compact_aliases(string value, OpportunityType expected)
    {
        Assert.Equal(expected, SalesOpportunityCommandSupport.ParseOpportunityType(value, OpportunityType.NewArrival).Value);
    }

    [Theory]
    [InlineData("StockCompletion", "تکمیل موجودی مغازه")]
    [InlineData("replenish", "تکمیل موجودی مغازه")]
    [InlineData("abandoned_cart", "سبد رهاشده")]
    [InlineData("winback", "بازگرداندن مشتری")]
    [InlineData("cross_sell", "مکمل\u200cفروشی")]
    [InlineData("upsell_pack", "ارتقای بسته/کارتن")]
    [InlineData("credit_available", "اعتبار آزاد")]
    [InlineData("new_arrival", "کالای مرتبط جدید")]
    public void ToPersian_uses_python_display_labels(string value, string expected)
    {
        Assert.Equal(expected, OpportunityTypeLabels.ToPersian(value));
    }
}
