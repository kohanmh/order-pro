using System.Diagnostics.Metrics;
using System.Net;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Metrics;
using OrderPro.BuildingBlocks.Infrastructure.Messaging;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed class CustomersMessagingTelemetryTests
{
    [Fact]
    public async Task Configured_metrics_exporter_posts_messaging_gauges_to_the_otlp_receiver()
    {
        var received = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        WebApplicationBuilder collectorBuilder = WebApplication.CreateSlimBuilder([]);
        collectorBuilder.WebHost.ConfigureKestrel(server => server.Listen(IPAddress.Loopback, 0));
        await using WebApplication collector = collectorBuilder.Build();
        collector.MapPost("/v1/metrics", async (HttpRequest request) =>
        {
            using var buffer = new MemoryStream();
            await request.Body.CopyToAsync(buffer, request.HttpContext.RequestAborted);
            received.TrySetResult(Encoding.UTF8.GetString(buffer.ToArray()));
            return Results.Ok();
        });

        CancellationToken ct = TestContext.Current.CancellationToken;
        await collector.StartAsync(ct);
        WebApplicationBuilder publisherBuilder = WebApplication.CreateSlimBuilder([]);
        publisherBuilder.Configuration["OTEL_EXPORTER_OTLP_METRICS_ENDPOINT"] = new Uri(
            new Uri(collector.Urls.Single()), "/v1/metrics").AbsoluteUri;
        publisherBuilder.Configuration["OTEL_EXPORTER_OTLP_METRICS_PROTOCOL"] = "http/protobuf";
        publisherBuilder.Services.AddModuleMessagingTelemetry("OrderPro.Telemetry.Test", publisherBuilder.Configuration);
        await using WebApplication publisher = publisherBuilder.Build();
        MeterProvider metrics = publisher.Services.GetRequiredService<MeterProvider>();
        using var meter = new Meter("OrderPro.ModuleOutbox");
        Gauge<long> gauge = meter.CreateGauge<long>("orderpro.outbox.acceptance_pending");
        gauge.Record(7);
        using var unifiedMeter = new Meter("OrderPro.ModuleMessaging");
        Counter<long> retries = unifiedMeter.CreateCounter<long>("orderpro.messaging.acceptance_confirmation_retries");
        retries.Add(1, new KeyValuePair<string, object?>("module", "customers"), new KeyValuePair<string, object?>("side", "destination"));
        Assert.True(metrics.ForceFlush(5_000));
        string payload = await received.Task.WaitAsync(TimeSpan.FromSeconds(8), ct);
        Assert.Contains("OrderPro.Telemetry.Test", payload, StringComparison.Ordinal);
        Assert.Contains("OrderPro.ModuleOutbox", payload, StringComparison.Ordinal);
        Assert.Contains("orderpro.outbox.acceptance_pending", payload, StringComparison.Ordinal);
        Assert.Contains("OrderPro.ModuleMessaging", payload, StringComparison.Ordinal);
        Assert.Contains("orderpro.messaging.acceptance_confirmation_retries", payload, StringComparison.Ordinal);
        Assert.Contains("destination", payload, StringComparison.Ordinal);
    }
}
