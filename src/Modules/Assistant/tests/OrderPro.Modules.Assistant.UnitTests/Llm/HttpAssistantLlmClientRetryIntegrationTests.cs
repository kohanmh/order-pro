using System.Net;
using System.Text;
using Microsoft.Extensions.Options;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Llm;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Application.Assistant;
using OrderPro.Modules.Assistant.Infrastructure.Llm;

namespace OrderPro.Modules.Assistant.UnitTests.Llm;

public sealed class HttpAssistantLlmClientRetryIntegrationTests
{
    private const string OkPayload = """{"choices":[{"message":{"content":"پاسخ آماده است"}}]}""";

    [Fact]
    public async Task Provider_timeout_retries_until_the_limit_and_records_duration()
    {
        using var handler = new QueueHandler(Hang, Hang, Hang);
        using var http = new HttpClient(handler, disposeHandler: false) { BaseAddress = new Uri("http://llm.test/") };
        HttpAssistantLlmClient sut = Client(http, maxAttempts: 3);

        Result<LlmCompletion> result = await sut.CompleteAsync([new LlmChatMessage("user", "سلام")], [], TimeSpan.FromMilliseconds(30), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(AssistantErrors.ProviderTimeout.Code, result.Error.Code);
        Assert.Equal(3, handler.Calls);
        Assert.Equal(3, sut.LastTrace.Attempts);
        Assert.True(sut.LastTrace.TimedOut);
        Assert.Equal(AssistantErrors.ProviderTimeout.Code, sut.LastTrace.ErrorCode);
        Assert.True(sut.LastTrace.DurationMilliseconds >= 0);
        Assert.Contains("دوباره ثبت نشد", ProviderFallback.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Provider_http_500_is_retried_and_a_later_success_is_used_once()
    {
        using var handler = new QueueHandler(Status(HttpStatusCode.InternalServerError), Ok);
        using var http = new HttpClient(handler, disposeHandler: false) { BaseAddress = new Uri("http://llm.test/") };
        HttpAssistantLlmClient sut = Client(http, maxAttempts: 3);

        Result<LlmCompletion> result = await sut.CompleteAsync([new LlmChatMessage("user", "سلام")], [], TimeSpan.FromSeconds(1), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, handler.Calls);
        Assert.Equal(2, sut.LastTrace.Attempts);
        Assert.Equal("پاسخ آماده است", result.Value.Content);
    }

    [Fact]
    public async Task Provider_http_429_stops_at_the_retry_limit()
    {
        using var handler = new QueueHandler(Status(HttpStatusCode.TooManyRequests), Status(HttpStatusCode.TooManyRequests), Status(HttpStatusCode.TooManyRequests));
        using var http = new HttpClient(handler, disposeHandler: false) { BaseAddress = new Uri("http://llm.test/") };
        HttpAssistantLlmClient sut = Client(http, maxAttempts: 3, delayMs: 1);

        Result<LlmCompletion> result = await sut.CompleteAsync([new LlmChatMessage("user", "سلام")], [], TimeSpan.FromSeconds(1), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Assistant.ProviderRateLimited", result.Error.Code);
        Assert.Equal(3, handler.Calls);
        Assert.Equal("Assistant.ProviderRateLimited", sut.LastTrace.ErrorCode);
        Assert.Equal(2, sut.LastTrace.Attempts - 1);
        Assert.InRange(sut.LastTrace.DurationMilliseconds, 1, 10_000);
    }

    [Fact]
    public async Task Late_response_is_cancelled_and_the_next_attempt_succeeds()
    {
        using var handler = new QueueHandler(Hang, Ok);
        using var http = new HttpClient(handler, disposeHandler: false) { BaseAddress = new Uri("http://llm.test/") };
        HttpAssistantLlmClient sut = Client(http, maxAttempts: 3);

        Result<LlmCompletion> result = await sut.CompleteAsync([new LlmChatMessage("user", "سلام")], [], TimeSpan.FromMilliseconds(30), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, handler.Calls);
        Assert.Equal(2, sut.LastTrace.Attempts);
    }

    [Fact]
    public void Repeated_cart_or_order_tool_is_not_started_again()
    {
        var ledger = new ToolCallLedger();

        Assert.True(ledger.TryBegin("add_to_cart", """{"product_id":"a"}"""));
        Assert.False(ledger.TryBegin("add_to_cart", """{"product_id":"a"}"""));
        Assert.True(ledger.TryBegin("place_order", """{"cartId":"a"}"""));
        Assert.False(ledger.TryBegin("place_order", """{"cartId":"a"}"""));
    }

    [Fact]
    public async Task Success_records_provider_request_model_and_tokens_without_credentials()
    {
        const string Secret = "sk-do-not-print";
        using var handler = new QueueHandler(Observed);
        using var http = new HttpClient(handler, disposeHandler: false) { BaseAddress = new Uri("http://llm.test/") };
        HttpAssistantLlmClient sut = Client(http, maxAttempts: 1);
        var turnId = Guid.Parse("11111111-1111-1111-1111-111111111111");

        Result<LlmCompletion> result = await sut.CompleteAsync([new LlmChatMessage("user", "سلام")], [], TimeSpan.FromSeconds(1), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("hdr-obs-1", sut.LastTrace.ProviderRequestId);
        Assert.Equal("deepseek-v4-flash", sut.LastTrace.Model);
        Assert.Equal(3, sut.LastTrace.PromptTokens);
        Assert.Equal(4, sut.LastTrace.CompletionTokens);
        Assert.Equal(7, sut.LastTrace.TotalTokens);
        Assert.False(sut.LastTrace.TimedOut);
        Assert.Null(sut.LastTrace.ErrorCode);
        string observation = ProviderObservation.From(sut.LastTrace, turnId, fallback: false);
        Assert.Contains("hdr-obs-1", observation, StringComparison.Ordinal);
        Assert.Contains("\"retryCount\":0", observation, StringComparison.Ordinal);
        Assert.Contains(turnId.ToString("D"), observation, StringComparison.Ordinal);
        Assert.DoesNotContain(Secret, observation, StringComparison.Ordinal);
    }

    private static Task<HttpResponseMessage> Observed(CancellationToken cancellationToken)
    {
        _ = cancellationToken;
        HttpResponseMessage response = new(HttpStatusCode.OK)
        {
            Content = new StringContent(
                """{"id":"body-id","model":"deepseek-v4-flash","usage":{"prompt_tokens":3,"completion_tokens":4,"total_tokens":7},"choices":[{"message":{"content":"سلام"}}],"apiKey":"sk-do-not-print"}""",
                Encoding.UTF8,
                "application/json")
        };
        response.Headers.TryAddWithoutValidation("x-request-id", "hdr-obs-1");
        return Task.FromResult(response);
    }

    private static async Task<HttpResponseMessage> Hang(CancellationToken cancellationToken)
    {
        await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        return new HttpResponseMessage(HttpStatusCode.OK);
    }

    private static Func<CancellationToken, Task<HttpResponseMessage>> Status(HttpStatusCode status) =>
        _ => Task.FromResult(new HttpResponseMessage(status));

    private static Task<HttpResponseMessage> Ok(CancellationToken cancellationToken)
    {
        _ = cancellationToken;
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(OkPayload, Encoding.UTF8, "application/json")
        });
    }

    private static HttpAssistantLlmClient Client(HttpClient http, int maxAttempts, int delayMs = 0) =>
        new(http, Options.Create(new AssistantLlmOptions
        {
            BaseUrl = "http://llm.test/",
            Model = "test-model",
            AuthMode = "none",
            MaxAttempts = maxAttempts,
            RetryBaseDelayMilliseconds = delayMs
        }));

    private sealed class QueueHandler : HttpMessageHandler
    {
        private readonly Queue<Func<CancellationToken, Task<HttpResponseMessage>>> steps = new();

        public QueueHandler(params Func<CancellationToken, Task<HttpResponseMessage>>[] planned)
        {
            foreach (Func<CancellationToken, Task<HttpResponseMessage>> step in planned)
            {
                steps.Enqueue(step);
            }
        }

        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Calls++;
            return steps.Dequeue()(cancellationToken);
        }
    }
}
