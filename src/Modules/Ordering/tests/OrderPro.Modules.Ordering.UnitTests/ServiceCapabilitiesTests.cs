using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Capabilities.Queries.GetServiceCapabilities;

namespace OrderPro.Modules.Ordering.UnitTests;

public sealed class ServiceCapabilitiesTests
{
    [Fact]
    public async Task QueryDoesNotRequireTenant()
    {
        var handler = new GetServiceCapabilitiesQueryHandler();

        Result<ServiceCapabilityResponse> result = await handler.Handle(
            new GetServiceCapabilitiesQuery(),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Null(typeof(GetServiceCapabilitiesQuery).GetProperty("TenantId"));
    }

    [Fact]
    public async Task HandlerReturnsOwnedCapabilities()
    {
        var handler = new GetServiceCapabilitiesQueryHandler();

        Result<ServiceCapabilityResponse> result = await handler.Handle(
            new GetServiceCapabilitiesQuery(),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        ServiceCapabilityResponse data = Assert.IsType<ServiceCapabilityResponse>(result.Value);
        Assert.Equal("Ordering", data.Service);
        Assert.Equal("OrderingDatabase", data.DataOwnership);
        Assert.Equal("Local ACID", data.ConsistencyModel);
        Assert.NotEmpty(data.Capabilities);
    }
}
