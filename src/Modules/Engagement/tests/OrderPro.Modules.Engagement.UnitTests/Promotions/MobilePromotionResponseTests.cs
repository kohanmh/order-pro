using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotions;

namespace OrderPro.Modules.Engagement.UnitTests.Promotions;

public sealed class MobilePromotionResponseTests
{
    [Fact]
    public void Contract_exposes_products_with_id_and_name_instead_of_product_ids()
    {
        string[] promotionProperties = typeof(MobilePromotionResponse)
            .GetProperties()
            .Select(property => property.Name)
            .ToArray();
        string[] productProperties = typeof(MobilePromotionProductResponse)
            .GetProperties()
            .Select(property => property.Name)
            .ToArray();

        Assert.Contains(nameof(MobilePromotionResponse.Products), promotionProperties);
        Assert.DoesNotContain("ProductIds", promotionProperties);
        Assert.Equal(["Id", "Name"], productProperties);
    }
}
