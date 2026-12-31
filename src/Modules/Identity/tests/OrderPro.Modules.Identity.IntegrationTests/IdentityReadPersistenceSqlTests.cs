using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderPro.Modules.Identity.Application.Settings.Queries;
using OrderPro.Modules.Identity.Domain.Devices.DeviceAccessControls;
using OrderPro.Modules.Identity.Domain.Users.UserProductCategories;
using OrderPro.Modules.Identity.Domain.RuntimeSettings;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using OrderPro.Modules.Identity.Application.Abstractions.Data;
using OrderPro.Modules.Identity.Application.Devices.Queries;
using OrderPro.Modules.Identity.Application.Otps.Queries;
using OrderPro.Modules.Identity.Application.Permissions.Queries;
using OrderPro.Modules.Identity.Application.PushSubscriptions.Queries;
using OrderPro.Modules.Identity.Application.Roles.Queries;
using OrderPro.Modules.Identity.Application.Session.Queries;
using OrderPro.Modules.Identity.Application.Users.Queries;
using OrderPro.Modules.Identity.Bootstrapper;
using OrderPro.Modules.Identity.Domain;
using OrderPro.Modules.Identity.Domain.Devices;
using OrderPro.Modules.Identity.Domain.Otps;
using OrderPro.Modules.Identity.Domain.PushSubscriptions;
using OrderPro.Modules.Identity.Domain.Roles;
using OrderPro.Modules.Identity.Domain.Sessions;
using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Infrastructure.Database;

namespace OrderPro.Modules.Identity.IntegrationTests;

public sealed class IdentityReadPersistenceSqlTests
{
    [Fact]
    public async Task Typed_queries_use_owned_read_principal_and_preserve_real_rows()
    {
        string? connection = Environment.GetEnvironmentVariable("ORDERPRO_IDENTITY_TEST_SQLSERVER");
        if (string.IsNullOrWhiteSpace(connection))
        {
            Assert.Skip("Use disposable loopback SQL Server.");
        }
        var admin = new SqlConnectionStringBuilder(connection) { InitialCatalog = "master" };
        Assert.StartsWith("127.0.0.1,", admin.DataSource, StringComparison.Ordinal);
        string database = $"OrderProIdentity_{Guid.NewGuid():N}";
        string reader = $"identity_read_{Guid.NewGuid():N}";
        string password = $"Fixture!{Guid.NewGuid():N}";
        var write = new SqlConnectionStringBuilder(admin.ConnectionString) { InitialCatalog = database };
        var read = new SqlConnectionStringBuilder(write.ConnectionString) { UserID = reader, Password = password };
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(65));
        CancellationToken ct = deadline.Token;
        await using SqlConnection master = new(admin.ConnectionString);
        try
        {
            await master.ExecuteAsync(new CommandDefinition($"CREATE LOGIN [{reader}] WITH PASSWORD = '{password}';", cancellationToken: ct));
            using var config = new ConfigurationManager
            {
                ["ConnectionStrings:ReadDatabase"] = read.ConnectionString,
                ["ConnectionStrings:WriteDatabase"] = write.ConnectionString
            };
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddSingleton<InsertOutboxMessagesInterceptor>();
            services.AddIdentityModule(config);
            await using ServiceProvider provider = services.BuildServiceProvider();
            DateTime now = DateTime.UtcNow;
            var userId = Guid.NewGuid();
            var user = User.Create("Fixture", "Identity", "identity@example.test", "09000000001", userId.ToString(), now);
            Device device = Device.Register(user.Id, AppClient.Customer, DevicePlatform.Web, 0, 5, now, deviceName: "Fixture web").Value;
            var otp = OtpCode.Issue(user.Mobile, "fixture-hash", now, now.AddMinutes(5));
            PushSubscription subscription = PushSubscription.Register(user.Id, "https://example.test/fixture", "synthetic", "synthetic", now).Value;
            Session session = Session.Start(user.Id, ClientType.Web, AppClient.Customer, "fixture-refresh-hash", now.AddHours(1), now.AddHours(1), now, externalSessionId: "fixture-session").Value;
            var categoryId = Guid.NewGuid();
            RuntimeSetting setting = RuntimeSetting.Create("fixture-key", "fixture-title", "fixture-value", null, false, now).Value;
            int roleId;
            int roleApplication;
            await using (AsyncServiceScope setup = provider.CreateAsyncScope())
            {
                IdentityDbContext db = setup.ServiceProvider.GetRequiredService<IdentityDbContext>();
                const string legacy = "20261213065652_AddCustomerRegistrationOtp";
                await MigrateAsync(provider, legacy, ct);
                var legacyId = Guid.NewGuid();
                await using (SqlConnection legacyConnection = new(write.ConnectionString))
                {
                    await legacyConnection.ExecuteAsync(new CommandDefinition("""
                        INSERT [identity].OutboxMessages (Id, Type, Content, OccurredOnUtc)
                        VALUES (@Id, N'UserRegisteredDomainEvent', N'{}', SYSUTCDATETIME());
                        """, new { Id = legacyId }, cancellationToken: ct));
                    SqlException blocked = await Assert.ThrowsAsync<SqlException>(() => MigrateAsync(provider, null, ct));
                    Assert.Equal(51501, blocked.Number);
                    await legacyConnection.ExecuteAsync(new CommandDefinition("""
                        UPDATE [identity].OutboxMessages SET ProcessedOnUtc=SYSUTCDATETIME() WHERE Id=@Id;
                        INSERT [identity].OutboxMessageConsumers (OutboxMessageId, Name) VALUES (@Id, N'legacy-handler');
                        """, new { Id = legacyId }, cancellationToken: ct));
                    await MigrateAsync(provider, null, ct);
                    Assert.Equal(1, await legacyConnection.ExecuteScalarAsync<int>(new CommandDefinition("""
                        SELECT COUNT(*) FROM [identity_messaging_archive].OutboxMessageConsumers WHERE OutboxMessageId=@Id;
                        """, new { Id = legacyId }, cancellationToken: ct)));
                    Assert.Equal(1, await legacyConnection.ExecuteScalarAsync<int>(new CommandDefinition("""
                        SELECT COUNT(*) FROM [identity].OutboxMessages WHERE Id=@Id AND EventId=@Id AND Status=2 AND EventKind=0;
                        """, new { Id = legacyId }, cancellationToken: ct)));
                    await MigrateAsync(provider, legacy, ct);
                    Assert.Equal(1, await legacyConnection.ExecuteScalarAsync<int>(new CommandDefinition("""
                        SELECT COUNT(*) FROM [identity].OutboxMessageConsumers WHERE OutboxMessageId=@Id;
                        """, new { Id = legacyId }, cancellationToken: ct)));
                    await MigrateAsync(provider, null, ct);
                }
                Role role = await db.Set<Role>().FirstAsync(item => item.IsActive, ct);
                roleId = role.Id;
                roleApplication = (int)role.Application;
                Assert.True(user.AddRole(role).IsSuccess);
                db.AddRange(user, device, otp, subscription, session, DeviceAccessControl.Create(user.Id, now), UserProductCategory.Create(user.Id, categoryId), setting);
                await setup.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(ct);
                SqlException rollbackBlocked = await Assert.ThrowsAsync<SqlException>(() => MigrateAsync(provider, legacy, ct));
                Assert.Equal(51503, rollbackBlocked.Number);
            }
            await using (SqlConnection writer = new(write.ConnectionString))
            {
                await writer.ExecuteAsync(new CommandDefinition($"CREATE USER [{reader}] FOR LOGIN [{reader}]; GRANT SELECT ON SCHEMA::[identity] TO [{reader}];", cancellationToken: ct));
            }

            await using (AsyncServiceScope scope = provider.CreateAsyncScope())
            {
                IServiceProvider sp = scope.ServiceProvider;
                IUserLookupQueryRepository users = sp.GetRequiredService<IUserLookupQueryRepository>();
                Assert.Equal(user.Id, (await users.GetUserAsync(user.Id, ct))!.Id);
                Assert.Equal(user.Id, (await users.GetSummaryAsync(user.Id, ct))!.Id);
                Assert.Equal(user.Id, Assert.Single(await users.GetUsersByIdsAsync([user.Id], ct)).Id);
                Assert.Equal(user.Id, Assert.Single(await users.SearchIdsAsync("Fixture Identity", ct)));
                Assert.Equal(user.Id, Assert.Single((await users.GetPageAsync("Fixture Identity", 1, 10, ct)).Items).Id);
                Assert.Equal(user.Id, await users.FindIdAsync(user.Id, ct));
                Assert.Equal(roleId, Assert.Single(await users.GetUserRolesAsync(user.Id, null, ct)).Id);
                Assert.Contains(await users.SearchUsersAsync("Fixture", null, null, null, 0, 10, ct), row => row.Id == user.Id);
                _ = await users.GetPermissionsAsync(user.Id.ToString(), ct);
                Assert.Equal(categoryId, Assert.Single(await users.GetCategoryIdsAsync(user.Id, ct)));

                IRoleLookupQueryRepository roles = sp.GetRequiredService<IRoleLookupQueryRepository>();
                Assert.Contains(await roles.GetAllAsync(null, ct), row => row.Id == roleId);
                Assert.Contains((await roles.GetPageAsync("", 1, 100, ct)).Items, row => row.Id == roleId);
                Assert.Equal(roleId, (await roles.GetDetailAsync(roleId, ct))!.Id);
                Assert.Contains((await roles.GetRoleUsersPageAsync(roleId, "", 1, 10, ct)).Items, row => row.Id == user.Id);
                (int[] PermissionIds, OrderPro.Modules.Identity.Application.Roles.Queries.GetRole.RolePermissionResponse[] Permissions) permissions = await roles.GetDetailPermissionsAsync(roleId, roleApplication, ct);
                Assert.NotEmpty(permissions.Permissions);
                Assert.NotEmpty(await sp.GetRequiredService<IPermissionQueryRepository>().GetAllAsync(ct));

                IDeviceAdminQueryRepository devices = sp.GetRequiredService<IDeviceAdminQueryRepository>();
                Assert.Equal(device.Id, (await devices.GetByIdAsync(device.Id, ct))!.Id);
                Assert.Equal(device.Id, Assert.Single((await devices.GetPageAsync(user.Id, "", 1, 10, ct)).Items).Id);
                Assert.NotNull(await devices.GetMaxActiveDevicesAsync(user.Id, ct));
                Assert.Null(await devices.GetAllowedDeviceAsync(user.Id, ct));
                Assert.Equal(device.Id, Assert.Single(await devices.GetUserDevicesAsync(user.Id, AppClient.Customer, ct)).Id);
                IOtpAdminQueryRepository otps = sp.GetRequiredService<IOtpAdminQueryRepository>();
                Assert.Equal(otp.Id, (await otps.GetByIdAsync(otp.Id, ct))!.Id);
                Assert.Equal(otp.Id, Assert.Single((await otps.GetPageAsync(user.Mobile, 1, 10, ct)).Items).Id);
                IPushSubscriptionAdminQueryRepository push = sp.GetRequiredService<IPushSubscriptionAdminQueryRepository>();
                Assert.Equal(subscription.Id, (await push.GetByIdAsync(subscription.Id, ct))!.Id);
                Assert.Equal(subscription.Id, Assert.Single((await push.GetPageAsync(user.Mobile, 1, 10, ct)).Items).Id);
                Assert.Equal(user.Id, Assert.Single(await push.GetContactsAsync([user.Id], ct)).Id);
                Assert.Equal(subscription.Id, Assert.Single(await push.GetActiveByUserIdsAsync([user.Id], ct)).Id);
                Assert.Equal(subscription.Id, Assert.Single(await push.GetActivePageAsync(Guid.Empty, 10, ct)).Id);
                Assert.Contains(await sp.GetRequiredService<IRuntimeSettingQueryRepository>().ListAsync(ct), row => row.Key == "fixture-key" && row.Value == "fixture-value");
                ISessionAdminQueryRepository sessions = sp.GetRequiredService<ISessionAdminQueryRepository>();
                Assert.Equal(session.Id, (await sessions.GetByIdAsync(session.Id, ct))!.Id);
                Assert.Equal(session.Id, Assert.Single((await sessions.GetPageAsync(user.Mobile, 1, 10, ct)).Items).Id);
                Assert.Equal(user.Id, (await sessions.GetSessionUserAsync(user.Id, ct))!.Id);
                Assert.NotNull(await sessions.GetBusinessContextAsync(user.Id, "fixture-session", ct));

                IOtpCommandRepository otpCommands = sp.GetRequiredService<IOtpCommandRepository>();
                Assert.Equal(1, await otpCommands.ConsumeAsync(otp.Id, "fixture-hash", now, ct));
                Assert.Equal(0, await otpCommands.ConsumeAsync(otp.Id, "fixture-hash", now, ct));
            }
            // Exercise the actual generic command repository and independent read-only query boundary.
            Guid settingId;
            await using (AsyncServiceScope create = provider.CreateAsyncScope())
            {
                RuntimeSetting added = RuntimeSetting.Create("fixture-crud", "CRUD fixture", "initial", null, false, now).Value;
                settingId = added.Id;
                create.ServiceProvider.GetRequiredService<IRuntimeSettingCommandRepository>().Add(added);
                await create.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(ct);
            }
            await using (AsyncServiceScope first = provider.CreateAsyncScope())
            {
                Assert.Contains(await first.ServiceProvider.GetRequiredService<IRuntimeSettingQueryRepository>().ListAsync(ct),
                    row => row.Key == "fixture-crud" && row.Value == "initial");
                IRuntimeSettingCommandRepository repository = first.ServiceProvider.GetRequiredService<IRuntimeSettingCommandRepository>();
                RuntimeSetting current = (await repository.GetByIdAsync(settingId, ct))!;
                current.Replace("updated", null, now.AddMinutes(1));
                await first.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(ct);
            }
            await using (AsyncServiceScope second = provider.CreateAsyncScope())
            {
                Assert.Contains(await second.ServiceProvider.GetRequiredService<IRuntimeSettingQueryRepository>().ListAsync(ct),
                    row => row.Key == "fixture-crud" && row.Value == "updated");
                IRuntimeSettingCommandRepository repository = second.ServiceProvider.GetRequiredService<IRuntimeSettingCommandRepository>();
                repository.Delete((await repository.GetByIdAsync(settingId, ct))!);
                await second.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(ct);
            }
            await using (AsyncServiceScope final = provider.CreateAsyncScope())
            {
                Assert.DoesNotContain(await final.ServiceProvider.GetRequiredService<IRuntimeSettingQueryRepository>().ListAsync(ct),
                    row => row.Key == "fixture-crud");
            }
            await using SqlConnection readOnly = new(read.ConnectionString);
            SqlException denied = await Assert.ThrowsAsync<SqlException>(() => readOnly.ExecuteAsync(
                new CommandDefinition("UPDATE [identity].Users SET FirstName=N'forbidden' WHERE Id=@Id;", new { user.Id }, cancellationToken: ct)));
            Assert.Equal(229, denied.Number);
            Assert.Equal("Fixture", await readOnly.ExecuteScalarAsync<string>(new CommandDefinition(
                "SELECT FirstName FROM [identity].Users WHERE Id=@Id;", new { user.Id }, cancellationToken: ct)));
            Assert.True(await readOnly.ExecuteScalarAsync<bool>(new CommandDefinition(
                "SELECT IsUsed FROM [identity].OtpCodes WHERE Id=@Id;", new { otp.Id }, cancellationToken: ct)));
        }
        finally
        {
            SqlConnection.ClearAllPools();
            await master.ExecuteAsync($"IF DB_ID(N'{database}') IS NOT NULL BEGIN ALTER DATABASE [{database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{database}]; END; IF SUSER_ID(N'{reader}') IS NOT NULL DROP LOGIN [{reader}];");
        }
    }

    private static async Task MigrateAsync(IServiceProvider provider, string? target, CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        IdentityDbContext context = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        await context.GetService<IMigrator>().MigrateAsync(target, cancellationToken);
    }
}
