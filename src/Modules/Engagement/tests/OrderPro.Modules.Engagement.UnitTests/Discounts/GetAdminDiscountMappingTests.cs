using OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscount;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.UnitTests.Discounts;

public sealed class GetAdminDiscountMappingTests
{
    [Fact]
    public void Combo_rules_null_or_blank_are_valid_empty()
    {
        Assert.True(GetAdminDiscountQueryHandler.TryMapComboRules(null, out ComboDiscountRules? missing));
        Assert.Null(missing);
        Assert.True(GetAdminDiscountQueryHandler.TryMapComboRules("   ", out ComboDiscountRules? blank));
        Assert.Null(blank);
    }

    [Fact]
    public void Combo_rules_reject_malformed_json_without_throwing()
    {
        Assert.False(GetAdminDiscountQueryHandler.TryMapComboRules("{not-json", out _));
    }
}