using System.Net;
using System.Text;
using Microsoft.Extensions.Options;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Llm;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Infrastructure.Llm;

namespace OrderPro.Modules.Assistant.UnitTests.Llm;

public sealed class HttpAssistantLlmClientResilienceTests
{
    [Fact]
    public async Task CompleteAsync_returns_provider_unavailable_when_configuration_is_missing()
    {
        using var handler = new StaticHandler(HttpStatusCode.OK, "{}");
        using var client = new HttpClient(handler)
        {
            BaseAddress = new Uri("http://llm.test/")
        };
        var sut = new HttpAssistantLlmClient(client, Options.Create(new AssistantLlmOptions()));

        Result<LlmCompletion> result = await sut.CompleteAsync(
            [],
            [],
            TimeSpan.FromMilliseconds(50),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal(AssistantErrors.ProviderUnavailable, result.Error);
    }

    [Fact]
    public async Task CompleteAsync_maps_non_success_provider_response()
    {
        using var handler = new StaticHandler(HttpStatusCode.BadGateway, "{}");
        using var client = new HttpClient(handler)
        {
            BaseAddress = new Uri("http://llm.test/")
        };
        var sut = new HttpAssistantLlmClient(client, Options.Create(Configured()));

        Result<LlmCompletion> result = await sut.CompleteAsync(
            [new LlmChatMessage("user", "سلام")],
            [],
            TimeSpan.FromSeconds(1),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal(AssistantErrors.ProviderUnavailable, result.Error);
    }

    [Fact]
    public async Task CompleteAsync_returns_provider_timeout_when_provider_does_not_finish()
    {
        using var handler = new DelayedHandler();
        using var client = new HttpClient(handler)
        {
            BaseAddress = new Uri("http://llm.test/")
        };
        var sut = new HttpAssistantLlmClient(client, Options.Create(Configured()));

        Result<LlmCompletion> result = await sut.CompleteAsync(
            [new LlmChatMessage("user", "سلام")],
            [],
            TimeSpan.FromMilliseconds(20),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(AssistantErrors.ProviderTimeout, result.Error);
    }

    [Fact]
    public async Task CompleteAsync_parses_tool_calls_and_visible_content()
    {
        const string payload = """
            {
              "choices": [
                {
                  "message": {
                    "content": "نتیجه آماده است",
                    "tool_calls": [
                      {
                        "id": "call-1",
                        "function": { "name": "search_products", "arguments": "{\\\"query\\\":\\\"آبمیوه\\\"}" }
                      }
                    ]
                  }
                }
              ]
            }
            """;
        using var handler = new StaticHandler(HttpStatusCode.OK, payload);
        using var client = new HttpClient(handler)
        {
            BaseAddress = new Uri("http://llm.test/")
        };
        var sut = new HttpAssistantLlmClient(client, Options.Create(Configured()));

        Result<LlmCompletion> result = await sut.CompleteAsync(
            [new LlmChatMessage("user", "محصول")],
            [new { type = "function", function = new { name = "search_products" } }],
            TimeSpan.FromSeconds(1),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal("نتیجه آماده است", result.Value.Content);
        Assert.Single(result.Value.ToolCalls);
        Assert.Equal("search_products", result.Value.ToolCalls[0].Name);
    }

    [Fact]
    public async Task CompleteAsync_rejects_malformed_success_payload_as_provider_unavailable()
    {
        using var handler = new StaticHandler(HttpStatusCode.OK, "{\"choices\":[]}");
        using var client = new HttpClient(handler)
        {
            BaseAddress = new Uri("http://llm.test/")
        };
        var sut = new HttpAssistantLlmClient(client, Options.Create(Configured()));

        Result<LlmCompletion> result = await sut.CompleteAsync(
            [new LlmChatMessage("user", "قیمت")],
            [],
            TimeSpan.FromSeconds(1),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal(AssistantErrors.ProviderUnavailable, result.Error);
    }

    private static AssistantLlmOptions Configured() => new()
    {
        BaseUrl = "http://llm.test/",
        Model = "test-model",
        AuthMode = "none",
        TimeoutSeconds = 1,
        MaxAttempts = 1,
        RetryBaseDelayMilliseconds = 0
    };

    private sealed class StaticHandler(HttpStatusCode statusCode, string payload) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(statusCode)
            {
                Content = new StringContent(payload, Encoding.UTF8, "application/json")
            });
    }

    private sealed class DelayedHandler : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK);
        }
    }
}
