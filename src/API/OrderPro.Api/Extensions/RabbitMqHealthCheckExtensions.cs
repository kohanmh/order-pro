using OrderPro.BuildingBlocks.Infrastructure.EventBus;
using RabbitMQ.Client;

namespace OrderPro.Api.Extensions;

internal static class RabbitMqHealthCheckExtensions
{
    public static IHealthChecksBuilder AddRabbitMqHealthCheck(
        this IHealthChecksBuilder builder,
        RabbitMqSettings settings)
    {
        return builder.AddRabbitMQ(async _ =>
        {
            var factory = new ConnectionFactory { Uri = BuildUri(settings) };
            return await factory.CreateConnectionAsync();
        });
    }

    private static Uri BuildUri(RabbitMqSettings settings)
    {
        var uri = new Uri(settings.Host);
        var builder = new UriBuilder(uri)
        {
            UserName = settings.Username,
            Password = settings.Password
        };

        return builder.Uri;
    }
}