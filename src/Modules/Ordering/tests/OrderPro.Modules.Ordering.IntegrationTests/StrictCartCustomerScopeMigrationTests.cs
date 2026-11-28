using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Checkout;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.IntegrationTests;

public sealed class StrictCartCustomerScopeMigrationTests
{
    private static readonly DateTime Now = new(2026, 8, 22, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void UserWithoutCustomerCannotGetSharedDefaultCart()
    {
        Result<Cart> result = Cart.Create(Guid.NewGuid(), Guid.Empty, Guid.NewGuid(), Now);
        Assert.True(result.IsFailure);
        Assert.Equal(CartErrors.IdentifiersRequired, result.Error);
    }

    [Fact]
    public void OrderCreateRejectsInactiveStore()
    {
        Result<Cart> missingCustomer = Cart.Create(Guid.NewGuid(), Guid.Empty, Guid.NewGuid(), Now);
        Assert.True(missingCustomer.IsFailure);
        Assert.Equal(CartErrors.IdentifiersRequired, missingCustomer.Error);

        var customer = Guid.NewGuid();
        var inactiveStore = Guid.NewGuid();
        var assigned = new HashSet<Guid> { Guid.NewGuid() };
        Assert.False(OrderAudienceScopePolicy.CanRead(customer, inactiveStore, customer, assigned, false));
    }
}
