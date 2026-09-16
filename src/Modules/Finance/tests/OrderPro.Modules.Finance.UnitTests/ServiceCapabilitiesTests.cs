using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Capabilities.Queries.GetServiceCapabilities;

namespace OrderPro.Modules.Finance.UnitTests;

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
        Assert.Equal("Finance", data.Service);
        Assert.Equal("FinanceDatabase", data.DataOwnership);
        Assert.Equal("Local ACID", data.ConsistencyModel);
        Assert.NotEmpty(data.Capabilities);
    }
}
