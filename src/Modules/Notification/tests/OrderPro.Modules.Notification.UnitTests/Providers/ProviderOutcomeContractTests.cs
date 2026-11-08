using OrderPro.Modules.Notification.Infrastructure.Channels;

namespace OrderPro.Modules.Notification.UnitTests.Providers;

public sealed class ProviderOutcomeContractTests
{
    [Theory]
    [InlineData("{\"success\":true}", true)]
    [InlineData("{\"isSuccess\":false,\"message\":\"rejected\"}", false)]
    [InlineData("{\"statusCode\":200}", true)]
    [InlineData("{\"statusCode\":500}", false)]
    [InlineData("{\"result\":\"success\"}", true)]
    [InlineData("{\"result\":\"error\"}", false)]
    public void Ghasedak_response_contract_is_normalized(string payload, bool expectedSuccess)
    {
        GhasedakRead result = GhasedakOutcome.Read(payload, httpSuccess: true);

        Assert.Equal(expectedSuccess, result.Success);
    }

    [Fact]
    public void Ghasedak_empty_http_error_is_not_reported_as_success()
    {
        GhasedakRead result = GhasedakOutcome.Read(string.Empty, httpSuccess: false);

        Assert.False(result.Success);
        Assert.Equal("empty-body", result.Message);
    }
}
