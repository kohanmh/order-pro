using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.UnitTests;

internal static class OrderingFactory
{
    public static T Value<T>(Result<T> result)
    {
        Assert.True(result.IsSuccess);
        return result.Value;
    }
}
