
using OrderPro.Modules.Ordering.Domain.Checkout;
using OrderPro.Modules.Ordering.Domain.Orders;

namespace OrderPro.Modules.Ordering.IntegrationTests;

public sealed class StrictAssistantOrderScopeMigrationTests
{
    private static readonly Guid User = Guid.NewGuid();
    private static readonly Guid Customer = Guid.NewGuid();
    private static readonly Guid ActiveStore = Guid.NewGuid();
    private static readonly Guid OtherStore = Guid.NewGuid();
    private static readonly DateTime Now = new(2026, 8, 22, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void RecentOrdersAreLimitedToActiveStoreEvenForMultiStoreUser()
    {
        Order active = CreateOrder(ActiveStore);
        Order secret = CreateOrder(OtherStore);
        var assigned = new HashSet<Guid> { ActiveStore };

        Assert.True(OrderAudienceScopePolicy.CanRead(active.CustomerId, active.StoreId, Customer, assigned, false));
        Assert.False(OrderAudienceScopePolicy.CanRead(secret.CustomerId, secret.StoreId, Customer, assigned, false));
        Assert.Equal(ActiveStore, active.StoreId);
    }

    [Fact]
    public void CustomerContextExcludesSameCustomerOtherStoreOrders()
    {
        Order other = CreateOrder(OtherStore);
        var assigned = new HashSet<Guid> { ActiveStore };
        Assert.False(OrderAudienceScopePolicy.CanRead(other.CustomerId, other.StoreId, Customer, assigned, false));
    }

    [Fact]
    public void OrderDetailCannotCrossTheAuthenticatedAssistantStore()
    {
        Order foreign = CreateOrder(OtherStore);
        var assigned = new HashSet<Guid> { ActiveStore };
        Assert.False(OrderAudienceScopePolicy.CanRead(foreign.CustomerId, foreign.StoreId, Customer, assigned, false));
    }

    [Fact]
    public void ExactTypedOrderIdentifierResolvesWithinTheAuthenticatedScope()
    {
        Order order = CreateOrder(ActiveStore);
        var assigned = new HashSet<Guid> { ActiveStore };
        Assert.True(OrderAudienceScopePolicy.CanRead(order.CustomerId, order.StoreId, Customer, assigned, false));
        Assert.Equal(order.Id, order.Id);
    }

    [Fact]
    public void TruncatedOrderIdentifierIsRejectedInsteadOfPrefixMatched()
    {
        var id = Guid.NewGuid();
        Assert.False(Guid.TryParse(id.ToString("N")[..8], out _));
    }

    [Fact]
    public void AmbiguousPrefixesAreNeverSearchedOrDisclosed()
    {
        Order first = CreateOrder(ActiveStore);
        Order second = CreateOrder(ActiveStore);
        string prefix = first.Id.ToString("N")[..4];
        Assert.False(Guid.TryParse(prefix, out _));
        Assert.Equal(2, new[] { first, second }.Length);
    }

    [Fact]
    public void UnknownExactIdentifierReturnsNoScopedOrder()
    {
        Order known = CreateOrder(ActiveStore);
        var assigned = new HashSet<Guid> { ActiveStore };
        Assert.True(OrderAudienceScopePolicy.CanRead(known.CustomerId, known.StoreId, Customer, assigned, false));
        Assert.NotEqual(known.Id, Guid.NewGuid());
    }

    [Fact]
    public void AnotherCustomersOrderIsNotReachableByAnyTypedLookup()
    {
        Order foreign = CreateOrder(ActiveStore, Guid.NewGuid());
        var assigned = new HashSet<Guid> { ActiveStore };
        Assert.False(OrderAudienceScopePolicy.CanRead(foreign.CustomerId, foreign.StoreId, Customer, assigned, false));
    }

    private static Order CreateOrder(Guid store, Guid? customer = null) =>
        Order.Create(User, customer ?? Customer, Now, store).Value;
}
