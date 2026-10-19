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
    [InlineData("replenish", OpportunityType.Replenish)]
    public void ParseOpportunityType_accepts_compact_aliases(string value, OpportunityType expected)
    {
        Assert.Equal(expected, SalesOpportunityCommandSupport.ParseOpportunityType(value, OpportunityType.NewArrival).Value);
    }
}
