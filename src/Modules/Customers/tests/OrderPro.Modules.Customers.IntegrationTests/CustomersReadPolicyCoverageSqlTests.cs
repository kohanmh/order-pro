using System.Data.Common;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomer;
using OrderPro.Modules.Customers.Application.Customers.Queries.CanAccessFinancialScope;
using OrderPro.Modules.Customers.Application.Customers.Queries.SearchCustomers;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomersByIds;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStores;
using OrderPro.Modules.Customers.Application.Stores.Queries.SearchStores;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStoresByIds;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStoresByCustomerIds;
using OrderPro.Modules.Customers.Infrastructure;
using OrderPro.Modules.Customers.Infrastructure.Database;
using OrderPro.Modules.Customers.PublicApi;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Fact]
    public Task Keyed_read_login_can_select_but_SQL_Server_denies_writes_and_foreign_schema_reads() =>
        WithQueryCoverageAsync(async (provider, seed, ct) =>
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            IServiceProvider services = scope.ServiceProvider;
            CustomersDbContext owner = services.GetRequiredService<CustomersDbContext>();
            await owner.Database.ExecuteSqlRawAsync("CREATE SCHEMA [query_fixture_other];", ct);
            await owner.Database.ExecuteSqlRawAsync("CREATE TABLE [query_fixture_other].[Private] ([Id] int NOT NULL);", ct);

            IDbConnectionFactory factory = services.GetRequiredKeyedService<IDbConnectionFactory>(typeof(CustomersQueryModule));
            await using DbConnection connection = await factory.OpenConnectionAsync(ct);
            Assert.Equal("orderpro_cust12e_query", await connection.ExecuteScalarAsync<string>(
                new CommandDefinition("SELECT ORIGINAL_LOGIN();", cancellationToken: ct)));
            Assert.Equal(4, await connection.ExecuteScalarAsync<int>(
                new CommandDefinition("SELECT COUNT(*) FROM [customers].[Customers];", cancellationToken: ct)));

            (string Sql, int Error)[] denied =
            [
                ("INSERT INTO [customers].[Countries] (Name,Code,IsActive) VALUES ('Denied','DEN',1);", 229),
                ("UPDATE [customers].[Customers] SET [Name] = 'Denied' WHERE 1=0;", 229),
                ("DELETE FROM [customers].[Customers] WHERE 1=0;", 229),
                ("CREATE TABLE [customers].[Denied] ([Id] int);", 262),
                ("SELECT [Id] FROM [query_fixture_other].[Private];", 229)
            ];
            IDapperQueryExecutor<CustomersQueryModule> executor = services.GetRequiredService<IDapperQueryExecutor<CustomersQueryModule>>();
            foreach ((string sql, int number) in denied)
            {
                SqlException deniedByServer = await Assert.ThrowsAsync<SqlException>(() =>
                    connection.ExecuteAsync(new CommandDefinition(sql, cancellationToken: ct)));
                Assert.Equal(number, deniedByServer.Number);
                await Assert.ThrowsAsync<InvalidOperationException>(() => executor.ExecuteScalarAsync<int>(
                    QueryConsistency.Eventual, "Customers.FixtureForbidden", sql, null, ct));
            }

            Assert.Equal(seed.Customer, (await SendCommandAsync(provider, new GetCustomerQuery(seed.Customer), ct)).Value.Id);
        });

    [Fact]
    public Task Broken_read_login_is_reported_by_MediatR_and_checkout_without_using_the_write_login() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            QuerySeed seed = await SeedQueryCoverageAsync(provider, ct);
            string[] before = await SnapshotCustomersAsync(provider, ct);
            foreach (Func<Task> read in new Func<Task>[]
            {
                () => SendCommandAsync(provider, new GetCustomerQuery(seed.Customer), ct),
                () => SendCommandAsync(provider, new GetStoresQuery(1, 10, seed.Customer), ct),
                () => SendCommandAsync(provider, new CanAccessFinancialScopeQuery(seed.Member, seed.Customer), ct)
            })
            {
                SqlException error = await Assert.ThrowsAsync<SqlException>(read);
                Assert.Equal(18456, error.Number);
            }

            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            ICustomerCheckoutApi checkout = scope.ServiceProvider.GetRequiredService<ICustomerCheckoutApi>();
            SqlException failedLease = await Assert.ThrowsAsync<SqlException>(() => checkout.WithActiveStoreAsync<int>(
                seed.Customer, seed.Store, _ => throw new InvalidOperationException("Checkout continuation must not run."), ct));
            Assert.Equal(18456, failedLease.Number);
            Assert.Equal(before, await SnapshotCustomersAsync(provider, ct));
        }, configureSettings: configuration =>
        {
            var broken = new SqlConnectionStringBuilder(configuration["ConnectionStrings:ReadDatabase"]) { Password = "InvalidFixturePassword01!" };
            configuration["ConnectionStrings:ReadDatabase"] = broken.ConnectionString;
        }, useDedicatedReadLogin: true);

    [Fact]
    public Task Checkout_read_transaction_uses_serializable_isolation_and_disposes_the_session_after_cancellation() =>
        WithQueryCoverageAsync(async (provider, seed, ct) =>
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            IServiceProvider services = scope.ServiceProvider;
            CustomersDbContext owner = services.GetRequiredService<CustomersDbContext>();
            ICustomerCheckoutApi checkout = services.GetRequiredService<ICustomerCheckoutApi>();
            await using var monitor = new SqlConnection(owner.Database.GetConnectionString());
            await monitor.OpenAsync(ct);
            var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(ct);
            Task<Result<int>> pending = checkout.WithActiveStoreAsync(seed.Customer, seed.Store, async token =>
            {
                entered.SetResult();
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
                return Result.Success(0);
            }, cancellation.Token);

            try
            {
                await entered.Task.WaitAsync(TimeSpan.FromSeconds(10), ct);
                const string isolation = """
                    SELECT transaction_isolation_level FROM sys.dm_exec_sessions
                    WHERE original_login_name = N'orderpro_cust12e_query' AND database_id = DB_ID();
                    """;
                Assert.Equal(4, await monitor.QuerySingleAsync<int>(new CommandDefinition(isolation, cancellationToken: ct)));
            }
            finally
            {
                await cancellation.CancelAsync();
            }
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
            Assert.Equal(0, await monitor.QuerySingleAsync<int>(new CommandDefinition("""
                SELECT COUNT(*) FROM sys.dm_exec_sessions
                WHERE original_login_name = N'orderpro_cust12e_query' AND database_id = DB_ID();
                """, cancellationToken: ct)));
            Assert.Equal("Stores.Inactive", (await checkout.WithActiveStoreAsync(
                seed.Customer, seed.ForeignStore, _ => Task.FromResult(Result.Success(1)), ct)).Error.Code);
            Assert.Equal(1, (await checkout.WithActiveStoreAsync(seed.Customer, seed.Store,
                _ => Task.FromResult(Result.Success(1)), ct)).Value);
        });

    [Fact]
    public Task Eventual_reads_can_use_a_read_only_database_while_Strong_requires_primary() =>
        WithQueryCoverageAsync(async (provider, seed, ct) =>
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            IServiceProvider services = scope.ServiceProvider;
            CustomersDbContext owner = services.GetRequiredService<CustomersDbContext>();
            var settings = new SqlConnectionStringBuilder(owner.Database.GetConnectionString());
            string database = settings.InitialCatalog;
            const string Prefix = "OrderProCommandTest_";
            Assert.StartsWith(Prefix, database, StringComparison.Ordinal);
            Assert.True(Guid.TryParseExact(database[Prefix.Length..], "N", out _));
            settings.InitialCatalog = "master";
            await using var admin = new SqlConnection(settings.ConnectionString);
            await admin.OpenAsync(ct);
            try
            {
                await admin.ExecuteAsync(new CommandDefinition(
                    $"ALTER DATABASE [{database}] SET READ_ONLY WITH ROLLBACK IMMEDIATE;", cancellationToken: ct));
                IDapperQueryExecutor<CustomersQueryModule> executor = services.GetRequiredService<IDapperQueryExecutor<CustomersQueryModule>>();
                Assert.Equal(database, await executor.ExecuteScalarAsync<string>(
                    QueryConsistency.Eventual, "Customers.FixtureReadRoute", "SELECT DB_NAME();", null, ct));
                await Assert.ThrowsAsync<InvalidOperationException>(() => executor.ExecuteScalarAsync<string>(
                    QueryConsistency.Strong, "Customers.FixturePrimary", "SELECT DB_NAME();", null, ct));
                await Assert.ThrowsAsync<InvalidOperationException>(() => SendCommandAsync(
                    provider, new SearchCustomersQuery(null, false, 1, null, seed.Member), ct));
                await Assert.ThrowsAsync<InvalidOperationException>(() => SendCommandAsync(
                    provider, new SearchStoresQuery(null, false, 1, null, seed.Member, seed.Customer), ct));
                await Assert.ThrowsAsync<InvalidOperationException>(() => SendCommandAsync(provider,
                    new GetCustomersByIdsQuery([seed.Customer]) { CallerId = seed.Member }, ct));
                await Assert.ThrowsAsync<InvalidOperationException>(() => SendCommandAsync(provider,
                    new GetStoresByIdsQuery([seed.Store]) { CallerId = seed.Member }, ct));
                await Assert.ThrowsAsync<InvalidOperationException>(() => SendCommandAsync(provider,
                    new GetStoresByCustomerIdsQuery([seed.Customer]) { CallerId = seed.Member }, ct));
                await using AsyncServiceScope internalScope = provider.CreateAsyncScope();
                ICustomerDirectoryApi internalApi = internalScope.ServiceProvider.GetRequiredService<ICustomerDirectoryApi>();
                Assert.Equal(seed.Customer, Assert.Single(await internalApi.GetCustomerNamesAsync([seed.Customer], ct)).Key);

                ICustomerCheckoutApi checkout = services.GetRequiredService<ICustomerCheckoutApi>();
                await Assert.ThrowsAsync<InvalidOperationException>(() => checkout.WithActiveStoreAsync<int>(
                    seed.Customer, seed.Store, _ => throw new InvalidOperationException("Unexpected continuation"), ct));
            }
            finally
            {
                await admin.ExecuteAsync(new CommandDefinition($"ALTER DATABASE [{database}] SET READ_WRITE;", cancellationToken: CancellationToken.None));
            }
        });
}
