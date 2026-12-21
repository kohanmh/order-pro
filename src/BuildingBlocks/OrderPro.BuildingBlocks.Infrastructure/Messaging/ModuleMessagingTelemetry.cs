using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Exporter;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace OrderPro.BuildingBlocks.Infrastructure.Messaging;

public static class ModuleMessagingTelemetry
{
    public static void AddModuleMessagingTelemetry(this IServiceCollection services, string serviceName, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(serviceName))
            .WithMetrics(metrics =>
            {
                metrics.AddMeter("OrderPro.ModuleInbox", "OrderPro.ModuleOutbox", "OrderPro.Customers.Messaging", "OrderPro.ModuleMessaging");
                if (configuration["OTEL_EXPORTER_OTLP_METRICS_ENDPOINT"] is not null || configuration["OTEL_EXPORTER_OTLP_ENDPOINT"] is not null)
                {
                    metrics.AddOtlpExporter(options => ConfigureExporter(options, configuration, "METRICS", "metrics"));
                }
            })
            .WithTracing(tracing =>
            {
                tracing.AddSource("OrderPro.ModuleOutbox");
                if (configuration["OTEL_EXPORTER_OTLP_TRACES_ENDPOINT"] is not null || configuration["OTEL_EXPORTER_OTLP_ENDPOINT"] is not null)
                {
                    tracing.AddOtlpExporter(options => ConfigureExporter(options, configuration, "TRACES", "traces"));
                }
            });
    }

    private static void ConfigureExporter(OtlpExporterOptions options, IConfiguration configuration, string signal, string path)
    {
        string? protocol = configuration[$"OTEL_EXPORTER_OTLP_{signal}_PROTOCOL"] ?? configuration["OTEL_EXPORTER_OTLP_PROTOCOL"];
        options.Protocol = protocol switch
        {
            "http/protobuf" => OtlpExportProtocol.HttpProtobuf,
            "grpc" => OtlpExportProtocol.Grpc,
            null => options.Protocol,
            _ => throw new InvalidOperationException("Unsupported OTLP protocol.")
        };
        string? signalEndpoint = configuration[$"OTEL_EXPORTER_OTLP_{signal}_ENDPOINT"];
        var endpoint = new Uri(signalEndpoint ?? configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]!, UriKind.Absolute);
        if (signalEndpoint is null && options.Protocol == OtlpExportProtocol.HttpProtobuf)
        {
            endpoint = new UriBuilder(endpoint) { Path = $"{endpoint.AbsolutePath.TrimEnd('/')}/v1/{path}" }.Uri;
        }

        options.Endpoint = endpoint;
    }
}
