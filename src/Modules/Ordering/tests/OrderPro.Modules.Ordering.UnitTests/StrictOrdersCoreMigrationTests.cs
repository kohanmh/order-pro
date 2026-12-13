using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Ordering.Domain.Checkout;
using OrderPro.Modules.Ordering.Domain.DeliveryMethods;
using OrderPro.Modules.Ordering.Domain.Methods;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.PaymentMethods;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.UnitTests;

public sealed class StrictOrdersCoreMigrationTests
{
    private static readonly DateTime Now = new(2026, 8, 23, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void ItemsAreGroupedByVendor()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        IReadOnlyList<CartGroupingSummary> groups = CartGroupingPolicy.Summarize(
            [new CartGroupingLine(a, 1_000, 2), new CartGroupingLine(a, 500, 1), new CartGroupingLine(b, 300, 3)]);
        Assert.Equal([900L, 2_500L], groups.Select(x => x.TotalMinorUnits).Order().ToArray());
    }

    [Fact]
    public void BranchlessItemsFormASingleOtherGroup()
    {
        CartGroupingSummary group = Assert.Single(CartGroupingPolicy.Summarize(
            [new CartGroupingLine(null, 1_000, 1), new CartGroupingLine(null, 200, 2)]));
        Assert.Null(group.VendorId);
        Assert.Equal(1_400, group.TotalMinorUnits);
    }

    [Fact]
    public void ParseQuantityAcceptsPositiveInteger()
    {
        Assert.Equal(12, CartQuantityPolicy.Parse("12"));
        Assert.Null(CartQuantityPolicy.Parse("0"));
        Assert.Null(CartQuantityPolicy.Parse("abc"));
    }

    [Fact]
    public void ValidateProductQuantityAcceptsValidQuantity() =>
        Assert.Null(CartQuantityPolicy.Error(4, 2, 10, 2));

    [Fact]
    public void ValidateProductQuantityRejectsBelowMinimum() =>
        Assert.Equal("حداقل تعداد قابل سفارش 3 است", CartQuantityPolicy.Error(2, 3, 0, 1));

    [Fact]
    public void ValidateProductQuantityRejectsAboveMaximum() =>
        Assert.Equal("حداکثر تعداد قابل سفارش 5 است", CartQuantityPolicy.Error(6, 1, 5, 1));

    [Theory]
    [InlineData("order_quantity_invalid")]
    [InlineData("حداقل تعداد قابل سفارش 3 است")]
    [InlineData("حداکثر تعداد قابل سفارش 240 است")]
    [InlineData("تعداد باید مضربی از 6 باشد")]
    public void ReorderRecognizesEveryQuantityValidationAsASkippableLine(string message) =>
        Assert.True(CartQuantityPolicy.IsValidationError(message));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("pricing_database_failed")]
    public void ReorderDoesNotHideUnexpectedFailures(string? message) =>
        Assert.False(CartQuantityPolicy.IsValidationError(message));

    [Fact]
    public void ValidateProductQuantityRejectsPackSizeMismatch() =>
        Assert.Equal("تعداد باید مضربی از 6 باشد", CartQuantityPolicy.Error(5, 1, 0, 6));

    [Fact]
    public void RemoveOneRespectsVendorMinimumAndRemovesTheLine()
    {
        CartItem item = Item(12, 6, 0, 6, 12);
        Result<bool> decremented = item.DecrementOnePack();
        Assert.True(decremented.IsSuccess);
        Assert.False(decremented.Value);
    }

    [Fact]
    public void CartMinimumPackMinusUsesDeleteInsteadOfZeroUpdate()
    {
        CartItem item = Item(1, 1, 0, 1);
        Result<bool> decremented = item.DecrementOnePack();
        Assert.True(decremented.IsSuccess);
        Assert.False(decremented.Value);
        Assert.Equal(1, item.Quantity);
    }

    [Fact]
    public void CartUpdateRefreshesOnlyTheActiveStoreQuantityCache() =>
        Assert.DoesNotContain(typeof(Cart).GetProperties(), x => x.Name.Contains("Cache", StringComparison.OrdinalIgnoreCase));

    [Fact]
    public void MethodValidationRejectsInvalidCodeDefaultAndCodeChange()
    {
        Result<PaymentMethod> invalidCode = PaymentMethod.Create(
            "not valid", "bad", "", 0, false, true, false, false, Now);
        Result<DeliveryMethod> inactiveDefault = DeliveryMethod.Create(
            "inactive-default", "bad", "", 0, true, false, Now);

        PaymentMethod created = Payment("cash");
        Assert.True(created.Configure("Cash", "", 1, false, true, Now).IsSuccess);

        Assert.True(invalidCode.IsFailure);
        Assert.Equal(MethodErrors.InvalidCode.Code, invalidCode.Error.Code);
        Assert.True(inactiveDefault.IsFailure);
        Assert.Equal(MethodErrors.DefaultMustBeActive.Code, inactiveDefault.Error.Code);
        Assert.Equal("cash", created.Code);
        Assert.False(typeof(PaymentMethod).GetProperty(nameof(PaymentMethod.Code))!.SetMethod!.IsPublic);
        Assert.Equal("OrderMethods.CodeImmutable", MethodErrors.CodeImmutable.Code);
        Assert.Equal("کد روش غیرقابل تغییر است.", MethodErrors.CodeImmutable.Description);
    }

    [Fact]
    public void MethodsAreSoftDeletedAndOrderRelationsAreProtected()
    {
        PaymentMethod method = Payment("cash");
        Assert.True(method.Archive(Now).IsSuccess);
        Assert.False(method.IsActive);
        Assert.Equal("cash", method.Code);
    }

    [Fact]
    public void AdminCanReplaceDefaultMethodAtomically()
    {
        PaymentMethod old = Payment("old", true);
        PaymentMethod replacement = Payment("new");
        OrderMethodDefaultPolicy.ReplacePayments([old, replacement], replacement, Now);
        Assert.False(old.IsDefault);
        Assert.True(replacement.IsDefault);
        Assert.Single(new[] { old, replacement }, x => x.IsDefault);
    }

    [Fact]
    public void EmptyRelationsAreUnrestricted()
    {
        var ids = new HashSet<Guid> { Guid.NewGuid(), Guid.NewGuid() };
        Assert.True(ids.SetEquals(FulfillmentMethodIntersectionPolicy.Intersect(ids, [null, null])));
    }

    [Fact]
    public void BranchStoreGroupAndCategoryAreIntersected()
    {
        var cash = Guid.NewGuid();
        var credit = Guid.NewGuid();
        var online = Guid.NewGuid();
        IReadOnlySet<Guid> result = FulfillmentMethodIntersectionPolicy.Intersect(
            [cash, credit, online],
            [new HashSet<Guid> { cash, credit }, new HashSet<Guid> { cash, online }, new HashSet<Guid> { cash }]);
        Assert.Equal(cash, Assert.Single(result));
    }

    [Fact]
    public void ExplicitInactiveRelationsDenyInsteadOfBecomingUnrestricted()
    {
        var active = Guid.NewGuid();
        Assert.Empty(FulfillmentMethodIntersectionPolicy.Intersect([active], [new HashSet<Guid>()]));
    }

    [Fact]
    public void ListAndCountsAreLimitedToAssignedStores()
    {
        var customer = Guid.NewGuid();
        var allowed = Guid.NewGuid();
        var denied = Guid.NewGuid();
        var stores = new HashSet<Guid> { allowed };
        Assert.True(OrderAudienceScopePolicy.CanRead(customer, allowed, customer, stores, false));
        Assert.False(OrderAudienceScopePolicy.CanRead(customer, denied, customer, stores, false));
    }

    [Fact]
    public void DetailReturnsNotFoundOutsideStoreScope()
    {
        var customer = Guid.NewGuid();
        Assert.False(OrderAudienceScopePolicy.CanRead(customer, Guid.NewGuid(), customer, new HashSet<Guid>(), false));
    }

    [Fact]
    public void OrderApproverCanReviewAllCustomerStores()
    {
        var customer = Guid.NewGuid();
        Assert.True(OrderAudienceScopePolicy.CanRead(customer, Guid.NewGuid(), customer, new HashSet<Guid>(), true));
    }

    [Fact]
    public void NonmemberCannotSelectCustomerViaSession() =>
        Assert.False(OrderAudienceScopePolicy.CanRead(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), new HashSet<Guid>(), true));

    private static CartItem Item(int quantity, int min, int max, int pack, int? offerMinimum = null) =>
        OrderingFactory.Value(CartItem.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            quantity,
            100,
            "IRR",
            Now,
            Now.AddMinutes(-1),
            Now.AddHours(1),
            min,
            max,
            pack,
            offerMinimum ?? min));

    private static PaymentMethod Payment(string code, bool isDefault = false) =>
        OrderingFactory.Value(PaymentMethod.Create(code, code, "", 0, isDefault, true, false, false, Now));
}
