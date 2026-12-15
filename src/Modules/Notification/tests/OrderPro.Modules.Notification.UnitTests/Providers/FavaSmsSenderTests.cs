using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using OrderPro.Modules.Notification.Application.Abstractions.Channels;
using OrderPro.Modules.Notification.Domain.Deliveries;
using OrderPro.Modules.Notification.Infrastructure.Channels;

namespace OrderPro.Modules.Notification.UnitTests.Providers;

public sealed class FavaSmsSenderTests
{
    [Fact]
    public async Task Otp_sends_one_recipient_with_fava_header_and_formatted_message()
    {
        using var transport = new ProviderHandler(Success);
        using var client = new HttpClient(transport);
        FavaSmsSender sender = CreateSender(client);
        Delivery delivery = CreateDelivery(otp: true);

        ChannelSendResult result = await sender.SendAsync(delivery, TestContext.Current.CancellationToken);

        Assert.Equal(ProviderOutcome.Sent, result.Outcome);
        Assert.Equal(1, transport.RequestCount);
        Assert.Equal("synthetic-key", transport.ApiKey);
        Assert.Equal("https://synthetic.invalid/sms/send/1tn", transport.Endpoint?.AbsoluteUri);
        using var body = JsonDocument.Parse(transport.Body!);
        Assert.Equal("کد تأیید: 123456", body.RootElement.GetProperty("Message").GetString());
        Assert.Equal(1, body.RootElement.GetProperty("DestinationNumbers").GetArrayLength());
        Assert.Equal(delivery.Destination, body.RootElement.GetProperty("DestinationNumbers")[0].GetString());
        Assert.Equal(delivery.Id.ToString("N"), body.RootElement.GetProperty("UserTag").GetString());
        Assert.Equal("synthetic-line", body.RootElement.GetProperty("SourceNumber").GetString());
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("")]
    [InlineData("<html>proxy failure</html>")]
    [InlineData("null")]
    [InlineData("{\"Status\":true,\"StatusCode\":0,\"Result\":[]}")]
    [InlineData("{\"Status\":true,\"StatusCode\":0,\"Result\":[null]}")]
    [InlineData("{\"Status\":false,\"StatusCode\":110,\"Result\":[]}")]
    [InlineData("{\"Status\":true,\"StatusCode\":0,\"Result\":[{\"Status\":8,\"MessageId\":100,\"DestinationNumber\":\"09123456789\"}]}")]
    [InlineData("{\"Status\":true,\"StatusCode\":0,\"Result\":[{\"Status\":0,\"MessageId\":0,\"DestinationNumber\":\"09123456789\"}]}")]
    [InlineData("{\"Status\":true,\"StatusCode\":0,\"Result\":[{\"Status\":0,\"MessageId\":100,\"DestinationNumber\":\"09123456780\"}]}")]
    public async Task Rejected_or_unknown_response_is_not_reported_as_sent(string response)
    {
        using var transport = new ProviderHandler(response);
        using var client = new HttpClient(transport);

        ChannelSendResult result = await CreateSender(client).SendAsync(CreateDelivery(otp: true),
            TestContext.Current.CancellationToken);

        Assert.Equal(ProviderOutcome.Failed, result.Outcome);
        Assert.Equal(1, transport.RequestCount);
    }

    [Theory]
    [InlineData(true, HttpStatusCode.BadGateway, ProviderOutcome.Failed)]
    [InlineData(true, HttpStatusCode.Unauthorized, ProviderOutcome.Failed)]
    [InlineData(true, HttpStatusCode.TooManyRequests, ProviderOutcome.Failed)]
    [InlineData(false, HttpStatusCode.BadGateway, ProviderOutcome.Retry)]
    [InlineData(false, HttpStatusCode.Unauthorized, ProviderOutcome.Failed)]
    public async Task Http_failure_never_uses_another_endpoint(bool otp, HttpStatusCode status, ProviderOutcome expected)
    {
        using var transport = new ProviderHandler(Success, status);
        using var client = new HttpClient(transport);

        ChannelSendResult result = await CreateSender(client).SendAsync(CreateDelivery(otp), TestContext.Current.CancellationToken);

        Assert.Equal(expected, result.Outcome);
        Assert.Equal(1, transport.RequestCount);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Ambiguous_otp_transport_failure_does_not_schedule_a_resend(bool timeout)
    {
        Exception failure = timeout ? new TaskCanceledException("synthetic timeout") : new HttpRequestException("synthetic failure");
        using var transport = new ProviderHandler("", failure: failure);
        using var client = new HttpClient(transport);

        ChannelSendResult result = await CreateSender(client).SendAsync(CreateDelivery(otp: true),
            TestContext.Current.CancellationToken);

        Assert.Equal(ProviderOutcome.Failed, result.Outcome);
        Assert.Equal(1, transport.RequestCount);
    }

    [Fact]
    public async Task Ordinary_sms_keeps_the_original_message()
    {
        using var transport = new ProviderHandler(Success);
        using var client = new HttpClient(transport);

        ChannelSendResult result = await CreateSender(client).SendAsync(CreateDelivery(otp: false),
            TestContext.Current.CancellationToken);

        Assert.Equal(ProviderOutcome.Sent, result.Outcome);
        using var body = JsonDocument.Parse(transport.Body!);
        Assert.Equal("original message", body.RootElement.GetProperty("Message").GetString());
    }

    private const string Success = """{"Status":true,"StatusCode":0,"Result":[{"Status":0,"MessageId":100,"DestinationNumber":"09123456789"}]}""";

    private static FavaSmsSender CreateSender(HttpClient client) => new(
        new ClientFactory(client), Options.Create(new SmsOptions { Enabled = true, Provider = "fava" }),
        Options.Create(new FavaSmsOptions
        {
            ApiKey = "synthetic-key", SendUrl = "https://synthetic.invalid/sms/send/1tn",
            SourceNumber = "synthetic-line", OtpMessageTemplate = "کد تأیید: {code}"
        }), NullLogger<FavaSmsSender>.Instance);

    private static Delivery CreateDelivery(bool otp) => Delivery.Create(NotificationChannel.Sms, null, null,
        "09123456789", otp ? """{"kind":"Otp","message":"123456","code":"123456"}"""
            : """{"kind":"Plain","message":"original message"}""",
        "synthetic", "synthetic-key", new DateTime(2026, 12, 15, 0, 0, 0, DateTimeKind.Utc),
        NotificationPurpose.Transactional).Value;

    private sealed class ClientFactory(HttpClient client) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => client;
    }

    private sealed class ProviderHandler(string response, HttpStatusCode status = HttpStatusCode.OK, Exception? failure = null)
        : HttpMessageHandler
    {
        public int RequestCount { get; private set; }
        public string? ApiKey { get; private set; }
        public Uri? Endpoint { get; private set; }
        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestCount++;
            ApiKey = request.Headers.GetValues("X-API-KEY").Single();
            Endpoint = request.RequestUri;
            Assert.NotNull(request.Content);
            Body = await request.Content.ReadAsStringAsync(cancellationToken);
            if (failure is not null)
            {
                throw failure;
            }
            return new HttpResponseMessage(status) { Content = new StringContent(response) };
        }
    }
}
