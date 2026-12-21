using System.Net.Http.Json;
using System.Text;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Fact]
    public async Task Unified_broker_permissions_separate_runtime_topology_and_confirmation_publication()
    {
        Uri rabbit = GetOutageRabbit();
        Uri management = GetOutageManagement();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(35));
        CancellationToken ct = deadline.Token;
        string suffix = Guid.NewGuid().ToString("N");
        string user = "runtime-" + suffix;
        string allowed = "runtime-traffic-" + suffix;
        string protectedExchange = "protected-confirmation-" + suffix;
        string credential = Guid.NewGuid().ToString("N");
        string vhost = Uri.EscapeDataString(rabbit.AbsolutePath.Trim('/'));
        using HttpClient adminApi = CreateRabbitManagementClient(management, rabbit);

        using HttpResponseMessage create = await adminApi.PutAsJsonAsync("api/users/" + user,
            new { password = credential, tags = string.Empty }, ct);
        create.EnsureSuccessStatusCode();
        try
        {
            using HttpResponseMessage provision = await adminApi.PutAsJsonAsync($"api/permissions/{vhost}/{user}",
                new { configure = "^" + allowed + "$", write = "^" + allowed + "$", read = "^" + allowed + "$" }, ct);
            provision.EnsureSuccessStatusCode();

            var amqp = new UriBuilder(rabbit) { Scheme = "amqp", Port = rabbit.Port };
            var admin = new ConnectionFactory { Uri = amqp.Uri };
            await using IConnection owner = await admin.CreateConnectionAsync(ct);
            await using IChannel provisioner = await owner.CreateChannelAsync(cancellationToken: ct);
            await provisioner.ExchangeDeclareAsync(protectedExchange, ExchangeType.Fanout, autoDelete: false, cancellationToken: ct);
            await provisioner.ExchangeDeclareAsync(allowed, ExchangeType.Fanout, autoDelete: false, cancellationToken: ct);
            try
            {
                var uri = new UriBuilder(amqp.Uri) { UserName = user, Password = credential };
                var runtime = new ConnectionFactory { Uri = uri.Uri };
                await using IConnection connection = await runtime.CreateConnectionAsync(ct);

                await using (IChannel channel = await connection.CreateChannelAsync(cancellationToken: ct))
                {
                    // Positive control for the same connection and assigned write permission.
                    await channel.ExchangeDeclareAsync(allowed, ExchangeType.Fanout, autoDelete: false, cancellationToken: ct);
                    await channel.BasicPublishAsync(allowed, string.Empty, Encoding.UTF8.GetBytes("synthetic fixture"), ct);
                    OperationInterruptedException denied = await Assert.ThrowsAnyAsync<OperationInterruptedException>(() =>
                        channel.ExchangeDeleteAsync(protectedExchange, cancellationToken: ct));
                    Assert.Equal(403, denied.ShutdownReason!.ReplyCode);
                }

                await using (IChannel channel = await connection.CreateChannelAsync(new CreateChannelOptions(
                    publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true), ct))
                {
                    await Assert.ThrowsAnyAsync<RabbitMQClientException>(() => channel.BasicPublishAsync(
                        protectedExchange, string.Empty, mandatory: true, Encoding.UTF8.GetBytes("synthetic confirmation"), ct).AsTask());
                    Assert.Equal((ushort)403, channel.CloseReason!.ReplyCode);
                }

                await provisioner.ExchangeDeclarePassiveAsync(protectedExchange, cancellationToken: ct);
            }
            finally
            {
                await provisioner.ExchangeDeleteAsync(allowed, cancellationToken: CancellationToken.None);
                await provisioner.ExchangeDeleteAsync(protectedExchange, cancellationToken: CancellationToken.None);
            }
        }
        finally
        {
            using HttpResponseMessage cleanup = await adminApi.DeleteAsync("api/users/" + user, CancellationToken.None);
            cleanup.EnsureSuccessStatusCode();
        }
    }
}
