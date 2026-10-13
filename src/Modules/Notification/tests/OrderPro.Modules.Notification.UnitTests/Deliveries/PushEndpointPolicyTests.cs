using System.Net;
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

    [Fact]
    public void Resolved_unique_local_and_site_local_are_blocked()
    {
        Uri endpoint = new("https://push.example.com/endpoint");
        Assert.True(PushEndpointPolicy.ValidateResolved(endpoint, [IPAddress.Parse("fd00::1")]).IsFailure);
        Assert.True(PushEndpointPolicy.ValidateResolved(endpoint, [IPAddress.Parse("fec0::1")]).IsFailure);
        Assert.True(PushEndpointPolicy.ValidateResolved(endpoint, [IPAddress.Parse("8.8.8.8")]).IsSuccess);
    }
}
