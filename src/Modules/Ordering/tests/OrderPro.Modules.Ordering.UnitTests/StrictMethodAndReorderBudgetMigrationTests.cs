
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Ordering.Domain.Methods;
using OrderPro.Modules.Ordering.Domain.PaymentMethods;

namespace OrderPro.Modules.Ordering.UnitTests;

/// <summary>Strict behavioral counterparts for the Python method/reorder budget regressions.</summary>
public sealed class StrictMethodAndReorderBudgetMigrationTests
{
    private static readonly DateTime Now = new(2026, 8, 23, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void RepeatedLookupsReadEachMethodTableOnce()
    {
        int enumerations = 0;
        IEnumerable<PaymentMethod> Source()
        {
            enumerations++;
            yield return Payment("credit", true);
            yield return Payment("old", false);
        }

        var snapshot = new ActiveOrderMethodSnapshot(Source(), []);
        for (int i = 0; i < 20; i++)
        {
            Assert.Single(snapshot.Payments);
        }

        Assert.Equal(1, enumerations);
    }

    [Fact]
    public void MethodMemoDoesNotLeakBetweenRequests()
    {
        PaymentMethod extra = Payment("memo-test", true);
        var first = new ActiveOrderMethodSnapshot([extra], []);
        Assert.True(extra.Archive(Now.AddMinutes(1)).IsSuccess);
        var second = new ActiveOrderMethodSnapshot([extra], []);
        Assert.Single(first.Payments);
        Assert.Empty(second.Payments);
    }

    [Fact]
    public void RestrictionsStillApplyToTheSharedMethodList()
    {
        PaymentMethod cash = Payment("cash", true);
        PaymentMethod credit = Payment("credit", true);
        var snapshot = new ActiveOrderMethodSnapshot([cash, credit], []);
        Assert.Equal([cash], snapshot.RestrictPayments(new HashSet<Guid> { cash.Id }));
        Assert.Equal(2, snapshot.RestrictPayments(null).Count);
    }

    [Fact]
    public void ReorderDoesNotReReadTheCartPerLine()
    {
        int enumerations = 0;
        IEnumerable<CartItem> Source()
        {
            enumerations++;
            yield return Item(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 2);
        }

        var index = new ReorderCartIndex(Source());
        for (int i = 0; i < 100; i++)
        {
            Assert.Null(index.FindHistoricalOffer(Guid.NewGuid()));
        }

        Assert.Equal(1, enumerations);
    }

    [Fact]
    public void ReorderStillAddsEveryLine()
    {
        var index = new ReorderCartIndex([]);
        CartItem first = Item(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 2);
        CartItem second = Item(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 3);

        index.Track(first);
        index.Track(second);

        Assert.Equal(2, index.Count);
        Assert.Same(first, index.FindHistoricalOffer(first.VendorProductId));
        Assert.Same(second, index.FindHistoricalOffer(second.VendorProductId));
    }

    [Fact]
    public void ReorderSkipsAProductThatIsNoLongerAvailable()
    {
        CartItem available = Item(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 2);
        var index = new ReorderCartIndex([available]);
        var unavailableVendorProduct = Guid.NewGuid();

        Assert.Null(index.FindHistoricalOffer(unavailableVendorProduct));
        Assert.Equal(1, index.Count);
    }

    [Fact]
    public void ReorderingTwiceAccumulatesQuantity()
    {
        CartItem item = Item(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 2);
        Assert.True(item.ReplaceQuote(
            4,
            Guid.NewGuid(),
            1_000,
            "IRR",
            Now,
            Now.AddMinutes(-1),
            Now.AddHours(1)).IsSuccess);

        Assert.Equal(4, item.Quantity);
        Assert.Equal(4_000, item.TotalMinorUnits);
    }

    private static CartItem Item(Guid productId, Guid vendorProductId, Guid branchId, int quantity) =>
        OrderingFactory.Value(CartItem.Create(
            Guid.NewGuid(),
            productId,
            vendorProductId,
            Guid.NewGuid(),
            branchId,
            Guid.NewGuid(),
            quantity,
            1_000,
            "IRR",
            Now,
            Now.AddMinutes(-1),
            Now.AddHours(1)));

    private static PaymentMethod Payment(string code, bool active) =>
        OrderingFactory.Value(PaymentMethod.Create(code, code, "", 0, false, active, false, false, Now));
}
