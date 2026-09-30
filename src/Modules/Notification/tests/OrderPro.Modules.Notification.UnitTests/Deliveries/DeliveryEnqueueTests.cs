using OrderPro.Modules.Notification.Application.Deliveries;
using OrderPro.Modules.Notification.Domain.Deliveries;

namespace OrderPro.Modules.Notification.UnitTests.Deliveries;

public sealed class DeliveryEnqueueTests
{
    [Fact]
    public void SmsJson_uses_camel_case_web_defaults()
    {
        string json = DeliveryEnqueue.SmsJson(SmsKind.Otp, "code is 123456", "123456");

        Assert.Contains("\"kind\":\"Otp\"", json, StringComparison.Ordinal);
        Assert.Contains("\"message\":\"code is 123456\"", json, StringComparison.Ordinal);
        Assert.Contains("\"code\":\"123456\"", json, StringComparison.Ordinal);
    }
}
