using MassTransit;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Api.Extensions;
using OrderPro.BuildingBlocks.Application;
using OrderPro.BuildingBlocks.Infrastructure.Composition;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using RabbitMQ.Client;

namespace OrderPro.ArchitectureTests.Layers;

public sealed class ModuleBootstrapperBrokerTests
{
    [Fact]
    public async Task Discovered_module_consumers_start_and_declare_the_existing_queues_on_a_disposable_broker()
    {
        string? endpoint = Environment.GetEnvironmentVariable("ORDERPRO_BOOTSTRAPPER_TEST_RABBITMQ");
        string? redis = Environment.GetEnvironmentVariable("ORDERPRO_BOOTSTRAPPER_TEST_REDIS");
        string? sql = Environment.GetEnvironmentVariable("ORDERPRO_MIGRATION_TEST_SQL");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(endpoint) || string.IsNullOrWhiteSpace(redis) || string.IsNullOrWhiteSpace(sql),
            "Requires disposable SQL Server, RabbitMQ and Redis fixtures.");

        var rabbit = new Uri(endpoint);
        Assert.Equal("127.0.0.1", rabbit.Host);
        Assert.StartsWith("127.0.0.1:", redis, StringComparison.Ordinal);
        var writer = new SqlConnectionStringBuilder(sql);
        Assert.StartsWith("127.0.0.1,", writer.DataSource, StringComparison.Ordinal);
        var reader = new SqlConnectionStringBuilder(writer.ConnectionString)
        {
            UserID = "bootstrapper_fixture_read", Password = "unused", IntegratedSecurity = false
        };
        using var configuration = new ConfigurationManager();
        configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:WriteDatabase"] = writer.ConnectionString,
            ["ConnectionStrings:ReadDatabase"] = reader.ConnectionString
        });

        IModuleBootstrapper[] modules = ModuleRegistrationExtensions.DiscoverModules();
        IServiceCollection services = new ServiceCollection().AddLogging();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddApplication([.. modules.Select(module => module.ApplicationAssembly)]);
        Action<IRegistrationConfigurator, string>[] callbacks = modules.ConfigureModuleConsumers(
            module => configuration.ForModule(module.Name), redis);
        services.AddMassTransit(registration =>
        {
            foreach (Action<IRegistrationConfigurator, string> configure in callbacks)
            {
                configure(registration, "bootstrapper-test");
            }

            registration.SetKebabCaseEndpointNameFormatter();
            registration.UsingRabbitMq((context, bus) =>
            {
                bus.Host(rabbit);
                bus.ConfigureEndpoints(context);
            });
        });
        services.AddOrderProModules(modules, module => configuration.ForModule(module.Name));

        await using ServiceProvider provider = services.BuildServiceProvider(validateScopes: true);
        IBusControl control = provider.GetRequiredService<IBusControl>();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(60));
        CancellationToken ct = deadline.Token;
        try
        {
            // Start the bus only, not the modules' jobs or external sender workers.
            await control.StartAsync(ct);
            var factory = new ConnectionFactory { Uri = new UriBuilder(rabbit) { Scheme = "amqp" }.Uri };
            await using IConnection connection = await factory.CreateConnectionAsync(ct);
            await using IChannel channel = await connection.CreateChannelAsync(cancellationToken: ct);
            foreach (IModuleBootstrapper module in modules.Where(module => module.ConsumerOrder.HasValue))
            {
                QueueDeclareOk queue = await channel.QueueDeclarePassiveAsync(ModuleMessagingRoutes.Queue(module.Name), ct);
                Assert.True(queue.ConsumerCount > 0, $"No consumer for {module.Name}.");
            }

            foreach (string endpointName in ModuleIntegrationEventRegistrationTests.Inbound.Select(route => route.Endpoint))
            {
                QueueDeclareOk queue = await channel.QueueDeclarePassiveAsync($"{endpointName}-bootstrapper-test", ct);
                Assert.True(queue.ConsumerCount > 0, $"No consumer for {endpointName}.");
            }
        }
        finally
        {
            await control.StopAsync(CancellationToken.None);
        }
    }
}