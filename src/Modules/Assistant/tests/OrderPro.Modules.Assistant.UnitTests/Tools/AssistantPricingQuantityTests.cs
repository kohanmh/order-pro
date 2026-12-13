using OrderPro.Modules.Assistant.Application.Abstractions.Catalog;
using OrderPro.Modules.Assistant.Application.Pricing;
using OrderPro.Modules.Assistant.UnitTests.Fakes;

namespace OrderPro.Modules.Assistant.UnitTests.Tools;

public sealed class AssistantPricingQuantityTests
{
    private static readonly Guid OilId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid CustomerId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid StoreId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Fact]
    public async Task ApplyOffersAsync_uses_requested_base_quantity_not_one()
    {
        FakePricingApi pricing = new()
        {
            SellPriceFor = (_, quantity) => quantity >= 12 ? 200_000m : 20_000m
        };
        AssistantProductHit[] products = [new(OilId, "روغن", null, null, true)];

        IReadOnlyList<AssistantProductHit> priced = await AssistantPricingQueries.ApplyOffersAsync(
            pricing,
            "token",
            CustomerId,
            StoreId,
            Guid.NewGuid(),
            products,
            new Dictionary<Guid, int> { [OilId] = 12 },
            TestContext.Current.CancellationToken);

        Assert.Equal(200_000m, priced[0].Price);
        Assert.Contains(pricing.ResolveCalls, call => call.ProductId == OilId && call.Quantity == 12);
        Assert.DoesNotContain(pricing.ResolveCalls, call => call.ProductId == OilId && call.Quantity == 1);
    }
}
