using System.Net;
using Asp.Versioning;
using Asp.Versioning.Builder;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.Customers.Presentation.Me;

namespace OrderPro.Modules.Customers.ContractTests;

public sealed class NeshanStoreMapTests
{
    [Theory]
    [InlineData(null, " ", null)]
    [InlineData("service.wrong", "web.fallback", null)]
    [InlineData("web.", null, null)]
    [InlineData("web.has spaces", null, null)]
    [InlineData("  ", " web.fallback ", "web.fallback")]
    [InlineData(" web.environment ", "web.fallback", "web.environment")]
    public async Task Maps_key_configuration_to_an_iframe_response(string? environmentKey, string? configuredKey, string? expectedKey)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["NESHAN_MAP_API_KEY"] = environmentKey,
            ["Neshan:MapApiKey"] = configuredKey,
            ["NESHAN_REVERSE_API_KEY"] = "reverse-test-key"
        });
        builder.Services.AddApiVersioning();
        await using WebApplication app = builder.Build();
        app.Urls.Add("http://127.0.0.1:0");
        ApiVersionSet versions = app.NewApiVersionSet().HasApiVersion(new ApiVersion(1, 0)).Build();
        new NeshanStoreMap().MapEndpoint(app.MapGroup("/v{version:apiVersion}").WithApiVersionSet(versions));

        await app.StartAsync(ct);
        using var client = new HttpClient { BaseAddress = new Uri(Assert.Single(app.Urls)) };
        using HttpResponseMessage response = await client.GetAsync("/v1/me/stores/neshan-map", ct);
        string html = await response.Content.ReadAsStringAsync(ct);

        Assert.DoesNotContain("reverse-test-key", html, StringComparison.Ordinal);
        if (expectedKey is null)
        {
            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
            Assert.Contains("neshan-not-configured", html, StringComparison.Ordinal);
        }
        else
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains($"data-key=\"{expectedKey}\"", html, StringComparison.Ordinal);
            Assert.Contains("img.leaflet-tile", html, StringComparison.Ordinal);
        }
    }
}
