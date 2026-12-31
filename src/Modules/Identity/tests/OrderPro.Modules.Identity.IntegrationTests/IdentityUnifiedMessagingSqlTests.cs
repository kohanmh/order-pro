using Dapper;
using MassTransit;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OrderPro.BuildingBlocks.Application;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Bootstrapper;
using OrderPro.Modules.Customers.Infrastructure.Database;
using OrderPro.Modules.Identity.Application.Abstractions.Data;
using OrderPro.Modules.Identity.Bootstrapper;
using OrderPro.Modules.Identity.Domain.Roles;
using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.IntegrationEvents;
using OrderPro.Modules.Identity.Infrastructure.Database;

namespace OrderPro.Modules.Identity.IntegrationTests;

public sealed class IdentityUnifiedMessagingSqlTests
{
    [Fact]
    public async Task Actual_identity_domain_events_reach_customers_through_durable_outbox_and_rabbitmq()
    {
        string? sqlEnvironment = Environment.GetEnvironmentVariable("ORDERPRO_IDENTITY_TEST_SQLSERVER");
        string? rabbitEnvironment = Environment.GetEnvironmentVariable("ORDERPRO_IDENTITY_TEST_RABBITMQ");
        if (string.IsNullOrWhiteSpace(sqlEnvironment) || string.IsNullOrWhiteSpace(rabbitEnvironment))
        {
            Assert.Skip("Use disposable loopback SQL Server and RabbitMQ.");
        }

        var admin = new SqlConnectionStringBuilder(sqlEnvironment) { InitialCatalog = "master" };
        Assert.StartsWith("127.0.0.1,", admin.DataSource, StringComparison.Ordinal);
        var rabbit = new Uri(rabbitEnvironment);
        Assert.Equal("127.0.0.1", rabbit.Host);
        string database = $"OrderProIdentityBus_{Guid.NewGuid():N}";
        string reader = $"identity_bus_read_{Guid.NewGuid():N}";
        string password = $"Fixture!{Guid.NewGuid():N}";
        var write = new SqlConnectionStringBuilder(admin.ConnectionString) { InitialCatalog = database };
        var read = new SqlConnectionStringBuilder(write.ConnectionString) { UserID = reader, Password = password };
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(90));
        CancellationToken ct = timeout.Token;

        await using SqlConnection master = new(admin.ConnectionString);
        try
        {
            await master.ExecuteAsync(new CommandDefinition($"CREATE LOGIN [{reader}] WITH PASSWORD = '{password}';", cancellationToken: ct));
            HostApplicationBuilder builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { DisableDefaults = true });
            builder.Configuration["ConnectionStrings:ReadDatabase"] = read.ConnectionString;
            builder.Configuration["ConnectionStrings:WriteDatabase"] = write.ConnectionString;
            builder.Configuration["Identity:Messaging:Unified:Delivery:PollMilliseconds"] = "75";
            builder.Configuration["Customers:Messaging:Unified:Enabled"] = "true";
            builder.Configuration["Customers:Messaging:Unified:ReadLegacyReceipts"] = "false";
            builder.Configuration["Customers:Messaging:Unified:Delivery:PollMilliseconds"] = "75";
            builder.Services.AddLogging();
            builder.Services.AddSingleton<IDateTimeProvider, FixtureClock>();
            builder.Services.AddApplication([IdentityModule.ApplicationAssembly, CustomersModule.ApplicationAssembly]);
            builder.Services.AddIdentityModule(builder.Configuration);
            builder.Services.AddCustomersModule(builder.Configuration);
            builder.Services.Configure<MassTransitHostOptions>(settings => settings.WaitUntilStarted = true);
            builder.Services.AddMassTransit(registration =>
            {
                string instance = $"identity-fixture-{Guid.NewGuid():N}";
                IdentityModule.ConfigureConsumers(builder.Configuration)(registration, instance);
                CustomersModule.ConfigureConsumers(builder.Configuration)(registration, instance);
                registration.UsingRabbitMq((context, bus) =>
                {
                    string[] credentials = rabbit.UserInfo.Split(':', 2);
                    bus.Host(rabbit.Host, (ushort)rabbit.Port, rabbit.AbsolutePath.Trim('/'), auth =>
                    {
                        auth.Username(Uri.UnescapeDataString(credentials[0]));
                        auth.Password(Uri.UnescapeDataString(credentials[1]));
                        auth.PublisherConfirmation = true;
                    });
                    bus.ConfigureEndpoints(context);
                });
            });
            using IHost host = builder.Build();
            DateTime now = DateTime.UtcNow;
            var first = User.Create("Fixture", "Registered", "registered@example.test", "09120000000", Guid.NewGuid().ToString(), now);
            var second = User.CreatePendingCustomer(Guid.NewGuid(), "Fixture", "Confirmed", "confirmed@example.test",
                "09120000001", "fixture-password", "fixture-proof", now.AddHours(1), now);
            Guid firstEvent = Assert.Single(first.DomainEvents()).Id;
            Guid secondEvent;
            await using (AsyncServiceScope setup = host.Services.CreateAsyncScope())
            {
                IdentityDbContext identity = setup.ServiceProvider.GetRequiredService<IdentityDbContext>();
                await identity.Database.MigrateAsync(ct);
                await setup.ServiceProvider.GetRequiredService<CustomersDbContext>().Database.MigrateAsync(ct);
                IUnitOfWork unit = setup.ServiceProvider.GetRequiredService<IUnitOfWork>();
                Role role = await identity.Set<Role>().FirstAsync(item => item.IsActive && item.Application == ApplicationType.Customer, ct);
                Assert.True(second.ConfirmCustomerMobile(second.Mobile, "0000006839", "fixture-proof", role, now).IsSuccess);
                secondEvent = Assert.Single(second.DomainEvents()).Id;
                var rolledBack = User.Create("Fixture", "Rollback", "rollback@example.test", "09120000002", Guid.NewGuid().ToString(), now);
                Guid rollbackEvent = Assert.Single(rolledBack.DomainEvents()).Id;
                Result failed = await unit.ExecuteRegistrationAsync(token =>
                {
                    identity.Add(rolledBack);
                    return Task.FromResult(Result.Failure(Error.Conflict("Fixture.Rollback", "fixture")));
                }, ct);
                Assert.True(failed.IsFailure);
                await using (SqlConnection verify = new(write.ConnectionString))
                {
                    Assert.Equal(0, await verify.ExecuteScalarAsync<int>(new CommandDefinition(
                        "SELECT COUNT(*) FROM [identity].OutboxMessages WHERE EventId=@Id", new { Id = rollbackEvent }, cancellationToken: ct)));
                    Assert.Equal(0, await verify.ExecuteScalarAsync<int>(new CommandDefinition(
                        "SELECT COUNT(*) FROM [identity].Users WHERE Id=@Id", new { rolledBack.Id }, cancellationToken: ct)));
                }
                // Restore the unchanged tracked role after the rolled-back transaction cleared the tracker.
                Role existingRole = await identity.Set<Role>().SingleAsync(item => item.Id == role.Id, ct);
                second.RemoveRole(role.Id);
                Assert.True(second.AddRole(existingRole).IsSuccess);
                identity.AddRange(first, second);
                await unit.SaveChangesAsync(ct);
            }

            await using SqlConnection writer = new(write.ConnectionString);
            await writer.ExecuteAsync(new CommandDefinition($"CREATE USER [{reader}] FOR LOGIN [{reader}]; GRANT SELECT ON SCHEMA::[identity] TO [{reader}]; GRANT SELECT ON SCHEMA::[customers] TO [{reader}];", cancellationToken: ct));
            await using SqlConnection observer = new(read.ConnectionString);
            Guid[] eventIds = [firstEvent, secondEvent];
            Guid[] userIds = [first.Id, second.Id];
            Assert.Equal(2, await observer.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(*) FROM [identity].OutboxMessages WHERE EventId IN @Ids AND EventKind=0 AND Status=0;", new { Ids = eventIds }, cancellationToken: ct)));

            await host.StartAsync(ct);
            try
            {
                await WaitForAsync(async () => await observer.ExecuteScalarAsync<int>(new CommandDefinition(
                    "SELECT COUNT(*) FROM [customers].InboxMessages WHERE EventId IN @Ids AND Status=3;", new { Ids = eventIds }, cancellationToken: ct)) == 2, ct);
                Assert.Equal(4, await observer.ExecuteScalarAsync<int>(new CommandDefinition(
                    "SELECT COUNT(*) FROM [identity].OutboxMessages WHERE EventId IN @Ids AND Status=2;", new { Ids = eventIds }, cancellationToken: ct)));
                Assert.Equal(2, await observer.ExecuteScalarAsync<int>(new CommandDefinition(
                    "SELECT COUNT(*) FROM [customers].CustomerMemberships WHERE UserId IN @Ids;", new { Ids = userIds }, cancellationToken: ct)));

                IBus bus = host.Services.GetRequiredService<IBus>();
                await bus.Publish(new UserRegisteredIntegrationEvent(firstEvent, now, first.Id, first.Email!, first.FirstName, first.LastName),
                    send => send.MessageId = Guid.NewGuid(), ct);
                await bus.Publish(new CustomerMobileConfirmedIntegrationEvent(secondEvent, now, second.Id, second.FirstName, second.LastName, second.Mobile, "0000006839"),
                    send => send.MessageId = Guid.NewGuid(), ct);
                await WaitForAsync(async () => await observer.ExecuteScalarAsync<int>(new CommandDefinition(
                    "SELECT COUNT(*) FROM [customers].InboxMessages WHERE EventId IN @Ids AND Status=3;", new { Ids = eventIds }, cancellationToken: ct)) >= 4, ct);
                Assert.Equal(2, await observer.ExecuteScalarAsync<int>(new CommandDefinition(
                    "SELECT COUNT(*) FROM [customers].CustomerMemberships WHERE UserId IN @Ids;", new { Ids = userIds }, cancellationToken: ct)));
                Assert.Equal(0, await observer.ExecuteScalarAsync<int>(new CommandDefinition(
                    "SELECT COUNT(*) FROM [customers].InboxMessages WHERE EventId IN @Ids AND Status=4;", new { Ids = eventIds }, cancellationToken: ct)));
            }
            finally
            {
                await host.StopAsync(CancellationToken.None);
            }
        }
        finally
        {
            SqlConnection.ClearAllPools();
            await master.ExecuteAsync($"IF DB_ID(N'{database}') IS NOT NULL BEGIN ALTER DATABASE [{database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{database}]; END; IF SUSER_ID(N'{reader}') IS NOT NULL DROP LOGIN [{reader}];");
        }
    }

    private static async Task WaitForAsync(Func<Task<bool>> predicate, CancellationToken cancellationToken)
    {
        while (!await predicate())
        {
            await Task.Delay(100, cancellationToken);
        }
    }

    private sealed class FixtureClock : IDateTimeProvider
    {
        public DateTime UtcNow => DateTime.UtcNow;
        public DateTime Now => DateTime.Now;
    }
}
