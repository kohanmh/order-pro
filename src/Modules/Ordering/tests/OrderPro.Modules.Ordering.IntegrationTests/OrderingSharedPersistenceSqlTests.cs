using System.Data.Common;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Methods.Queries.GetAllOrderMethods;
using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.PaymentMethods;
using OrderPro.Modules.Ordering.Infrastructure.Database;
using OrderPro.Modules.Ordering.Infrastructure.Methods;
using OrderPro.Modules.Ordering.Infrastructure.Methods.Queries;

namespace OrderPro.Modules.Ordering.IntegrationTests;

public sealed class OrderingSharedPersistenceSqlTests
{
    [Fact]
    public async Task Generic_command_repository_and_read_only_query_repository_prove_real_crud_and_concurrent_replay()
    {
        string? configured = Environment.GetEnvironmentVariable("ORDERPRO_ORDERING_TEST_SQLSERVER");
        if (string.IsNullOrWhiteSpace(configured))
        {
            Assert.Skip("ORDERPRO_ORDERING_TEST_SQLSERVER is not set.");
        }
        var admin = new SqlConnectionStringBuilder(configured) { InitialCatalog = "master" };
        Assert.StartsWith("127.0.0.1,", admin.DataSource, StringComparison.Ordinal);
        string database = $"OrderPro_OrderingCrud_{Guid.NewGuid():N}";
        var settings = new SqlConnectionStringBuilder(admin.ConnectionString) { InitialCatalog = database };
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using var master = new SqlConnection(admin.ConnectionString);
        await master.OpenAsync(ct);
        try
        {
            DbContextOptions<OrderingDbContext> options = new DbContextOptionsBuilder<OrderingDbContext>()
                .UseSqlServer(settings.ConnectionString, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "ordering")).Options;
            await using (var context = new OrderingDbContext(options))
            {
                await context.Database.MigrateAsync(ct);
                Assert.False(context.Database.HasPendingModelChanges());
            }

            // Test the actual SQL user, not just SQL string validation.
            await using var sql = new SqlConnection(settings.ConnectionString);
            await sql.OpenAsync(ct);
            await sql.ExecuteAsync("CREATE USER [OrderingReader] WITHOUT LOGIN; GRANT SELECT ON SCHEMA::ordering TO [OrderingReader];");
            var connectionFactory = new ReadPrincipalFactory(settings.ConnectionString);
            var queries = new OrderMethodQueryRepository(OrderingPersistenceFixture.QueryExecutor(connectionFactory));

            await using (var context = new OrderingDbContext(options))
            {
                var owner = new OrderingUnitOfWork(context);
                await using (Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction = await context.Database.BeginTransactionAsync(ct))
                {
                    Assert.Throws<InvalidOperationException>(owner.ReleaseCommittedTracking);
                }
                var repository = new PaymentMethodCommandRepository(OrderingPersistenceFixture.RepositoryContext(context));
                repository.Add(PaymentMethod.Create("uncommitted-test", "Uncommitted", null, 0, false, true, false, false, DateTime.UtcNow).Value);
                Assert.Throws<InvalidOperationException>(owner.ReleaseCommittedTracking);
            }

            foreach (int contenders in new[] { 2, 5, 10 })
            {
                string code = $"migration-test-{contenders}";
                var payload = new { Code = code, Name = "Fixture method" };
                int stages = 0;
                var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                Task<Result<Guid>>[] tasks = Enumerable.Range(0, contenders).Select(async _ =>
                {
                    await using var context = new OrderingDbContext(options);
                    var owner = new OrderingUnitOfWork(context);
                    var repository = new PaymentMethodCommandRepository(OrderingPersistenceFixture.RepositoryContext(context));
                    IBusinessIdempotency<OrderingWriteModule> executor = OrderingPersistenceFixture.Idempotency(context);
                    IdempotencyExecution<OrderingWriteModule, Result<Guid>> operation = OrderingIdempotency.Define("test-create-payment", code, payload);
                    await start.Task.WaitAsync(ct);
                    return await owner.ExecuteSerializableAsync(token => executor.ExecuteAsync(operation, _ =>
                    {
                        Interlocked.Increment(ref stages);
                        Result<PaymentMethod> created = PaymentMethod.Create(code, payload.Name, null, 0, false, true, false, false, DateTime.UtcNow);
                        Assert.True(created.IsSuccess);
                        repository.Add(created.Value);
                        return Task.FromResult(Result.Success(created.Value.Id));
                    }, token), OrderingErrors.ConcurrencyConflict, OrderingErrors.IdempotencyConflict, ct);
                }).ToArray();
                start.SetResult();
                Result<Guid>[] outcomes = await Task.WhenAll(tasks);
                Assert.All(outcomes, outcome => Assert.True(outcome.IsSuccess, outcome.IsFailure ? outcome.Error.Code : string.Empty));
                Guid id = Assert.Single(outcomes.Select(outcome => outcome.Value).Distinct());
                Assert.Equal(1, stages);
                Assert.Equal(1, await sql.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM ordering.PaymentMethods WHERE Code=@code;", new { code }));
                Assert.Equal(1, await sql.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM ordering.IdempotencyRecords WHERE IdempotencyKey=@code AND ResourceId=@id AND CompletedAtUtc IS NOT NULL;", new { code, id }));

                OrderMethodLookupResponse first = Assert.Single(await queries.LookupAsync("payment", id.ToString(), ct));
                Assert.Equal(payload.Name, first.Name);
                await using (var context = new OrderingDbContext(options))
                {
                    var repository = new PaymentMethodCommandRepository(OrderingPersistenceFixture.RepositoryContext(context));
                    PaymentMethod entity = Assert.IsType<PaymentMethod>(await repository.GetByIdAsync(id, ct));
                    Assert.True(entity.Configure("Updated fixture method", null, 5, false, true, DateTime.UtcNow).IsSuccess);
                    await new OrderingUnitOfWork(context).SaveChangesAsync(ct);
                }
                Assert.Equal("Updated fixture method", Assert.Single(await queries.LookupAsync("payment", id.ToString(), ct)).Name);
                await using (DbConnection read = await connectionFactory.OpenConnectionAsync(ct))
                {
                    SqlException denied = await Assert.ThrowsAsync<SqlException>(() => read.ExecuteAsync("UPDATE ordering.PaymentMethods SET SortOrder=9 WHERE Id=@id;", new { id }));
                    Assert.Equal(229, denied.Number);
                }

                await using (var context = new OrderingDbContext(options))
                {
                    var repository = new PaymentMethodCommandRepository(OrderingPersistenceFixture.RepositoryContext(context));
                    repository.Delete(Assert.IsType<PaymentMethod>(await repository.GetByIdAsync(id, ct)));
                    await new OrderingUnitOfWork(context).SaveChangesAsync(ct);
                }
                Assert.Empty(await queries.LookupAsync("payment", id.ToString(), ct));
                Assert.Equal(0, await sql.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM ordering.PaymentMethods WHERE Id=@id;", new { id }));
            }
        }
        finally
        {
            SqlConnection.ClearAllPools();
            if (await master.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM sys.databases WHERE name=@database", new { database }) != 0)
            {
                await master.ExecuteAsync($"ALTER DATABASE [{database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{database}];");
            }
        }
    }

    private sealed class ReadPrincipalFactory(string connectionString) : IDbConnectionFactory
    {
        public async ValueTask<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
        {
            var settings = new SqlConnectionStringBuilder(connectionString) { Pooling = false };
            var connection = new SqlConnection(settings.ConnectionString);
            try
            {
                await connection.OpenAsync(cancellationToken);
                await connection.ExecuteAsync(new CommandDefinition("EXECUTE AS USER = 'OrderingReader';", cancellationToken: cancellationToken));
                return connection;
            }
            catch
            {
                await connection.DisposeAsync();
                throw;
            }
        }
    }
}
