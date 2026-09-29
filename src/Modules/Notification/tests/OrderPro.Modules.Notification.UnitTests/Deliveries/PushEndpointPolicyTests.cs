using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Notification.Domain.Deliveries;

namespace OrderPro.Modules.Notification.UnitTests.Deliveries;

public sealed class PushEndpointPolicyTests
{
    [Fact]
    public void Https_public_host_is_accepted()
    {
        Result<Uri> result = PushEndpointPolicy.Validate("https://fcm.googleapis.com/fcm/send/token");
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void Loopback_and_http_are_rejected()
    {
        Assert.True(PushEndpointPolicy.Validate("http://example.com/push").IsFailure);
        Assert.True(PushEndpointPolicy.Validate("https://127.0.0.1/push").IsFailure);
        Assert.True(PushEndpointPolicy.Validate("https://192.168.1.10/push").IsFailure);
    }
}
