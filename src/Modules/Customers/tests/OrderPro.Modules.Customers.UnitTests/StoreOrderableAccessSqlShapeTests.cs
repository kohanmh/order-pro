using System.Reflection;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetDiscountAudience;

namespace OrderPro.Modules.Customers.UnitTests;

public sealed class StoreOrderableAccessSqlShapeTests
{
    [Fact]
    public void Slim_orderable_access_helper_keeps_delegated_scope_parameter()
    {
        MethodInfo? canOrder = typeof(StoreOrderableAccess).GetMethod(
            "CanOrderAsync",
            BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        Assert.NotNull(canOrder);
        Assert.Contains(canOrder.GetParameters(), parameter => parameter.Name == "delegated");
        Assert.Contains(canOrder.GetParameters(), parameter => parameter.Name == "userId");
        Assert.Contains(canOrder.GetParameters(), parameter => parameter.Name == "customerId");
        Assert.Contains(canOrder.GetParameters(), parameter => parameter.Name == "storeId");
    }
}
