using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Capabilities.Queries.ServiceCapabilities;

namespace OrderPro.Modules.FieldSales.UnitTests;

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
        Assert.Equal("FieldSales", data.Service);
        Assert.Equal("FieldSalesDatabase", data.DataOwnership);
        Assert.NotEmpty(data.Capabilities);
    }
}
