using Microsoft.Extensions.Logging.Abstractions;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Infrastructure.Http;

namespace OrderPro.Modules.Assistant.UnitTests.Identity;

public sealed class AuthTokenHandlerTests
{
    [Theory]
    [InlineData("mobile-jwt")]
    [InlineData("")]
    public async Task Retired_identity_http_route_never_forwards_a_bearer(string bearer)
    {
        var gateway = new HttpAssistantGateway(NullLogger<HttpAssistantGateway>.Instance);
        OrderPro.BuildingBlocks.Domain.Result<string> result = await gateway.SendAsync("Assistant.Identity", "POST", "v1/identity/runtime-settings/values", bearer, "{}", TestContext.Current.CancellationToken);
        Assert.True(result.IsFailure);
        Assert.Equal(AssistantErrors.DependencyUnavailable.Code, result.Error.Code);
    }
}