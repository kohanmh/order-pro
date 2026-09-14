using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetServiceCapabilities;

namespace OrderPro.Modules.Customers.UnitTests;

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
        Assert.Equal("Customer", data.Service);
        Assert.Equal("CustomerDatabase", data.DataOwnership);
        Assert.NotEmpty(data.Capabilities);
    }
}
