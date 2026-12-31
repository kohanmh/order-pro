using OrderPro.Modules.Engagement.Bootstrapper;
#pragma warning disable IDE0007
#pragma warning disable IDE0008
#pragma warning disable CA2100
using System.Diagnostics;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;
using OrderPro.Modules.Engagement.Application.Discounts.Commands.ReserveDiscounts;
using OrderPro.Modules.Engagement.Application.Discounts.Commands.TransitionDiscountReservation;
using OrderPro.Modules.Engagement.Application.Discounts.Queries.QuoteDiscounts;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;
using OrderPro.Modules.Engagement.Domain.DiscountUsages;
using OrderPro.Modules.Engagement.Domain.DiscountReservations;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Infrastructure;
using OrderPro.Modules.Engagement.Infrastructure.Database;

namespace OrderPro.Modules.Engagement.IntegrationTests;

/// <summary>
/// SQL Server reservation checks on a throwaway database. Each concurrent
/// request uses its own scope and DbContext.
/// </summary>
public sealed class DiscountReservationConcurrencySqlTests
{
    [Fact]
    public async Task Independent_orders_reserve_concurrently_without_a_global_lock()
    {
        await using ReservationSqlHost host = await ReservationSqlHost.CreateAsync();
        const int count = 20;
        var products = Enumerable.Range(0, count).Select(_ => Guid.NewGuid()).ToArray();
        for (int i = 0; i < count; i++)
        {
            await host.InsertProductDiscountAsync($"IND-{i:00}", products[i], usageLimit: 0);
        }

        await host.InsertUnrelatedRunningDiscountsAsync(200);

        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<Result<DiscountReservationResponse>>[] tasks =
        [
            .. Enumerable.Range(0, count).Select(async i =>
            {
                await start.Task;
                return await host.ReserveAsync(Guid.NewGuid(), products[i], $"ind-{i}");
            })
        ];
        var watch = Stopwatch.StartNew();
        start.SetResult();
        Result<DiscountReservationResponse>[] results = await Task.WhenAll(tasks);
        watch.Stop();

        Assert.All(results, result => Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Code : ""));
        Assert.Equal(count, results.Select(result => result.Value.ReservationId).Distinct().Count());
        Assert.True(watch.ElapsedMilliseconds < 15_000, $"Independent reservations took {watch.ElapsedMilliseconds} ms.");
        WriteMetric($"INDEPENDENT_20 elapsedMs={watch.ElapsedMilliseconds} success={results.Count(result => result.IsSuccess)}");

        await using var sql = new SqlConnection(host.ConnectionString);
        await sql.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = sql.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM [engagement].[DiscountReservations];";
        Assert.Equal(count, (int)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken) ?? 0));
    }

    [Fact]
    public async Task Shared_usage_limit_never_exceeds_capacity()
    {
        await using ReservationSqlHost host = await ReservationSqlHost.CreateAsync();
        Guid productId = Guid.NewGuid();
        Guid discountId = await host.InsertProductDiscountAsync("CAP-10", productId, usageLimit: 10);

        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<Result<DiscountReservationResponse>>[] tasks =
        [
            .. Enumerable.Range(0, 20).Select(async i =>
            {
                await start.Task;
                return await host.ReserveAsync(Guid.NewGuid(), productId, $"cap-{i}");
            })
        ];
        start.SetResult();
        Result<DiscountReservationResponse>[] results = await Task.WhenAll(tasks);

        int succeeded = results.Count(result => result.IsSuccess);
        int rejected = results.Count(result =>
            result.IsFailure && result.Error.Code is "Discounts.CapacityExhausted" or "DiscountReservations.SchemeChanged");
        Assert.Equal(10, succeeded);
        Assert.Equal(10, rejected);

        await using var sql = new SqlConnection(host.ConnectionString);
        await sql.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = sql.CreateCommand();
        command.CommandText =
            """
            SELECT ReservedUsageCount, UsageCount, UsageLimit
            FROM [engagement].[Discounts]
            WHERE Id = @Id;
            """;
        command.Parameters.AddWithValue("@Id", discountId);
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        Assert.True(await reader.ReadAsync(TestContext.Current.CancellationToken));
        Assert.Equal(10, reader.GetInt32(0));
        Assert.Equal(0, reader.GetInt32(1));
        Assert.Equal(10, reader.GetInt32(2));
    }

    [Fact]
    public async Task Duplicate_idempotency_key_creates_one_reservation()
    {
        await using ReservationSqlHost host = await ReservationSqlHost.CreateAsync();
        Guid productId = Guid.NewGuid();
        await host.InsertProductDiscountAsync("DUP-1", productId, usageLimit: 5);
        Guid orderId = Guid.NewGuid();
        Guid customerId = Guid.NewGuid();
        Guid itemId = Guid.NewGuid();
        Guid paymentMethodId = Guid.NewGuid();

        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<Result<DiscountReservationResponse>>[] tasks =
        [
            .. Enumerable.Range(0, 20).Select(async _ =>
            {
                await start.Task;
                return await host.ReserveAsync(orderId, productId, "same-key", customerId, itemId, paymentMethodId);
            })
        ];
        start.SetResult();
        Result<DiscountReservationResponse>[] results = await Task.WhenAll(tasks);

        Assert.All(results, result => Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Code : ""));
        Assert.Single(results.Select(result => result.Value.ReservationId).Distinct());

        await using var sql = new SqlConnection(host.ConnectionString);
        await sql.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = sql.CreateCommand();
        command.CommandText = "SELECT ReservedUsageCount FROM [engagement].[Discounts];";
        Assert.Equal(1, (int)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken) ?? 0));
    }

    [Fact]
    public async Task Scoped_candidate_load_does_not_read_unrelated_running_schemes()
    {
        await using ReservationSqlHost host = await ReservationSqlHost.CreateAsync();
        Guid productId = Guid.NewGuid();
        Guid matchId = await host.InsertProductDiscountAsync("MATCH", productId, usageLimit: 0);
        await host.InsertUnrelatedRunningDiscountsAsync(1000);

        await using EngagementSchemeReaderFixture schemeReader = await EngagementSchemeReaderFixture.CreateAsync(host.ConnectionString);
        var watch = Stopwatch.StartNew();
        IReadOnlyList<DiscountCandidate> candidates = await schemeReader.Schemes.LoadRunningAsync(
            DateTime.UtcNow,
            excludeRequiresCode: false,
            scope: new DiscountSchemeScope(
                [productId],
                [],
                Guid.NewGuid(),
                [],
                [],
                [],
                FilterAudienceCategories: true),
            cancellationToken: TestContext.Current.CancellationToken);
        watch.Stop();

        Assert.Contains(candidates, candidate => candidate.Scheme.Id == matchId);
        Assert.True(candidates.Count < 50, $"Scoped load returned {candidates.Count} candidates.");
        Assert.True(watch.ElapsedMilliseconds < 5_000, $"Scoped candidate load took {watch.ElapsedMilliseconds} ms.");
    }

    [Fact]
    public async Task Empty_discount_reservation_does_not_touch_unrelated_schemes()
    {
        await using ReservationSqlHost host = await ReservationSqlHost.CreateAsync();
        await host.InsertUnrelatedRunningDiscountsAsync(50);
        Guid productId = Guid.NewGuid();
        Result<DiscountReservationResponse> reserved =
            await host.ReserveAsync(Guid.NewGuid(), productId, "empty-1");
        Assert.True(reserved.IsSuccess, reserved.IsFailure ? reserved.Error.Code : "");
        Assert.Empty(reserved.Value.Quote.Applied ?? []);

        await using var sql = new SqlConnection(host.ConnectionString);
        await sql.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = sql.CreateCommand();
        command.CommandText =
            """
            SELECT
                (SELECT COUNT(*) FROM [engagement].[DiscountReservations]),
                (SELECT COUNT(*) FROM [engagement].[DiscountReservationEntries]),
                (SELECT ISNULL(SUM(ReservedUsageCount), 0) FROM [engagement].[Discounts]);
            """;
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        Assert.True(await reader.ReadAsync(TestContext.Current.CancellationToken));
        Assert.Equal(1, reader.GetInt32(0));
        Assert.Equal(0, reader.GetInt32(1));
        Assert.Equal(0, reader.GetInt32(2));
    }

    [Fact]
    public async Task Shared_discounts_lock_in_stable_order_without_deadlock()
    {
        await using ReservationSqlHost host = await ReservationSqlHost.CreateAsync();
        Guid productId = Guid.NewGuid();
        Guid first = await host.InsertProductDiscountAsync("LOCK-A", productId, usageLimit: 0);
        Guid second = await host.InsertProductDiscountAsync("LOCK-B", productId, usageLimit: 0);

        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<Result<DiscountReservationResponse>>[] tasks =
        [
            .. Enumerable.Range(0, 8).Select(async i =>
            {
                await start.Task;
                return await host.ReserveAsync(Guid.NewGuid(), productId, $"lock-{i}");
            })
        ];
        start.SetResult();
        Result<DiscountReservationResponse>[] results = await Task.WhenAll(tasks);
        Assert.All(results, result => Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Code : ""));

        await using var sql = new SqlConnection(host.ConnectionString);
        await sql.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = sql.CreateCommand();
        command.CommandText =
            """
            SELECT Id, ReservedUsageCount
            FROM [engagement].[Discounts]
            WHERE Id IN (@First, @Second);
            """;
        command.Parameters.AddWithValue("@First", first);
        command.Parameters.AddWithValue("@Second", second);
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        var reserved = new Dictionary<Guid, int>();
        while (await reader.ReadAsync(TestContext.Current.CancellationToken))
        {
            reserved[reader.GetGuid(0)] = reader.GetInt32(1);
        }

        Assert.Equal(8, reserved[first]);
        Assert.Equal(8, reserved[second]);
    }

    [Fact]
    public async Task Concurrent_commit_and_release_leave_one_terminal_state()
    {
        await using ReservationSqlHost host = await ReservationSqlHost.CreateAsync();
        Guid productId = Guid.NewGuid();
        Guid discountId = await host.InsertProductDiscountAsync("TERM-1", productId, usageLimit: 5);
        Result<DiscountReservationResponse> reserved =
            await host.ReserveAsync(Guid.NewGuid(), productId, "term-reserve");
        Assert.True(reserved.IsSuccess, reserved.IsFailure ? reserved.Error.Code : "");

        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<Result<DiscountReservationResponse>> commit = Task.Run(async () =>
        {
            await start.Task;
            return await host.TransitionAsync(reserved.Value.ReservationId, commit: true, "term-commit");
        });
        Task<Result<DiscountReservationResponse>> release = Task.Run(async () =>
        {
            await start.Task;
            return await host.TransitionAsync(reserved.Value.ReservationId, commit: false, "term-release");
        });
        start.SetResult();
        Result<DiscountReservationResponse>[] results = await Task.WhenAll(commit, release);
        string codes = string.Join(",", results.Select(result => result.IsSuccess ? "ok" : result.Error.Code));
        Assert.True(results.Count(result => result.IsSuccess) == 1, codes);
        Assert.True(
            results.Count(result => result.IsFailure && result.Error.Code == "DiscountReservations.Terminal") == 1,
            codes);

        await using var sql = new SqlConnection(host.ConnectionString);
        await sql.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = sql.CreateCommand();
        command.CommandText =
            """
            SELECT r.State, d.ReservedUsageCount, d.UsageCount
            FROM [engagement].[DiscountReservations] AS r
            CROSS JOIN [engagement].[Discounts] AS d
            WHERE r.Id = @ReservationId AND d.Id = @DiscountId;
            """;
        command.Parameters.AddWithValue("@ReservationId", reserved.Value.ReservationId);
        command.Parameters.AddWithValue("@DiscountId", discountId);
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        Assert.True(await reader.ReadAsync(TestContext.Current.CancellationToken));
        string state = reader.GetString(0);
        Assert.Equal(0, reader.GetInt32(1));
        if (state == "Committed")
        {
            Assert.Equal(1, reader.GetInt32(2));
        }
        else
        {
            Assert.Equal("Released", state);
            Assert.Equal(0, reader.GetInt32(2));
        }
    }

    [Fact]
    public async Task Repeated_release_does_not_restore_quota_twice()
    {
        await using ReservationSqlHost host = await ReservationSqlHost.CreateAsync();
        Guid productId = Guid.NewGuid();
        Guid discountId = await host.InsertProductDiscountAsync("REL-1", productId, usageLimit: 5);
        Result<DiscountReservationResponse> reserved =
            await host.ReserveAsync(Guid.NewGuid(), productId, "rel-reserve");
        Assert.True(reserved.IsSuccess, reserved.IsFailure ? reserved.Error.Code : "");

        Result<DiscountReservationResponse> first =
            await host.TransitionAsync(reserved.Value.ReservationId, commit: false, "rel-1");
        Result<DiscountReservationResponse> second =
            await host.TransitionAsync(reserved.Value.ReservationId, commit: false, "rel-1");
        Assert.True(first.IsSuccess, first.IsFailure ? first.Error.Code : "");
        Assert.True(second.IsSuccess, second.IsFailure ? second.Error.Code : "");

        await using var sql = new SqlConnection(host.ConnectionString);
        await sql.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = sql.CreateCommand();
        command.CommandText =
            "SELECT ReservedUsageCount, UsageCount FROM [engagement].[Discounts] WHERE Id = @Id;";
        command.Parameters.AddWithValue("@Id", discountId);
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        Assert.True(await reader.ReadAsync(TestContext.Current.CancellationToken));
        Assert.Equal(0, reader.GetInt32(0));
        Assert.Equal(0, reader.GetInt32(1));
    }

    [Fact]
    public async Task Retry_after_release_reuses_the_same_order_reservation()
    {
        await using ReservationSqlHost host = await ReservationSqlHost.CreateAsync();
        Guid productId = Guid.NewGuid();
        Guid discountId = await host.InsertProductDiscountAsync("RETRY-1", productId, usageLimit: 1);
        Guid orderId = Guid.NewGuid();
        Guid customerId = Guid.NewGuid();
        Guid itemId = Guid.NewGuid();
        Guid paymentMethodId = Guid.NewGuid();
        Result<DiscountReservationResponse> first =
            await host.ReserveAsync(orderId, productId, "retry-reserve", customerId, itemId, paymentMethodId, TestContext.Current.CancellationToken);
        Assert.True(first.IsSuccess, first.IsFailure ? first.Error.Code : "");

        Result<DiscountReservationResponse> released =
            await host.TransitionAsync(first.Value.ReservationId, commit: false, "retry-release");
        Assert.True(released.IsSuccess, released.IsFailure ? released.Error.Code : "");

        Result<DiscountReservationResponse> retried =
            await host.ReserveAsync(orderId, productId, "retry-reserve", customerId, itemId, paymentMethodId, TestContext.Current.CancellationToken);
        Assert.True(retried.IsSuccess, retried.IsFailure ? retried.Error.Code : "");
        Assert.Equal(first.Value.ReservationId, retried.Value.ReservationId);
        Assert.Equal("Reserved", retried.Value.State);

        await using var sql = new SqlConnection(host.ConnectionString);
        await sql.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = sql.CreateCommand();
        command.CommandText =
            """
            SELECT
                (SELECT COUNT(*) FROM [engagement].[DiscountReservations]),
                (SELECT ReservedUsageCount FROM [engagement].[Discounts] WHERE Id = @Id),
                (SELECT State FROM [engagement].[DiscountReservations] WHERE Id = @ReservationId);
            """;
        command.Parameters.AddWithValue("@Id", discountId);
        command.Parameters.AddWithValue("@ReservationId", first.Value.ReservationId);
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        Assert.True(await reader.ReadAsync(TestContext.Current.CancellationToken));
        Assert.Equal(1, reader.GetInt32(0));
        Assert.Equal(1, reader.GetInt32(1));
        Assert.Equal("Reserved", reader.GetString(2));
    }

    [Fact]
    public async Task Candidate_and_reserve_timings_are_recorded_for_growing_catalogs()
    {
        await using ReservationSqlHost host = await ReservationSqlHost.CreateAsync();
        Guid productId = Guid.NewGuid();
        Guid matchId = await host.InsertProductDiscountAsync("PERF", productId, usageLimit: 0);
        int[] sizes = [100, 1000, 9000];
        int inserted = 0;
        foreach (int size in sizes)
        {
            await host.InsertUnrelatedRunningDiscountsAsync(size - inserted);
            inserted = size;
            await host.MeasureCandidateLoadAsync(productId, matchId, size);
        }

        await host.MeasureLegacyRunningLoadAsync(9000);

        var samples = new List<long>();
        for (int i = 0; i < 8; i++)
        {
            var watch = Stopwatch.StartNew();
            Result<DiscountReservationResponse> reserved =
                await host.ReserveAsync(Guid.NewGuid(), productId, $"perf-{i}");
            watch.Stop();
            Assert.True(reserved.IsSuccess, reserved.IsFailure ? reserved.Error.Code : "");
            samples.Add(watch.ElapsedMilliseconds);
        }

        samples.Sort();
        WriteMetric(
            $"RESERVE_AFTER n={samples.Count} min={samples[0]} median={samples[samples.Count / 2]} max={samples[^1]} p95={Percentile(samples, 0.95)}");
    }

    [Fact]
    public async Task Cancel_while_waiting_for_discount_lock_leaves_no_reservation()
    {
        await using ReservationSqlHost host = await ReservationSqlHost.CreateAsync();
        Guid productId = Guid.NewGuid();
        Guid discountId = await host.InsertProductDiscountAsync("CANCEL-1", productId, usageLimit: 5);

        await using var holder = new SqlConnection(host.ConnectionString);
        await holder.OpenAsync(TestContext.Current.CancellationToken);
        await using SqlTransaction holdTx = (SqlTransaction)await holder.BeginTransactionAsync(
            TestContext.Current.CancellationToken);
        await using (var lockCommand = holder.CreateCommand())
        {
            lockCommand.Transaction = holdTx;
            lockCommand.CommandText =
                """
                DECLARE @result int;
                EXEC @result = sp_getapplock
                    @Resource = @resource,
                    @LockMode = 'Exclusive',
                    @LockOwner = 'Transaction',
                    @LockTimeout = 0;
                SELECT @result;
                """;
            lockCommand.Parameters.AddWithValue("@resource", $"engagement:discount:{discountId:N}");
            object? granted = await lockCommand.ExecuteScalarAsync(TestContext.Current.CancellationToken);
            Assert.True(granted is int code && code >= 0, $"Holder lock failed: {granted}");
        }

        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));
        Exception cancelled = await Assert.ThrowsAnyAsync<Exception>(
            () => host.ReserveCancellableAsync(Guid.NewGuid(), productId, "cancel-wait", cts.Token));
        Assert.True(
            cancelled is OperationCanceledException
            || cancelled is SqlException
            || cancelled.InnerException is OperationCanceledException
            || cancelled.InnerException is SqlException,
            cancelled.GetType().FullName);

        await holdTx.RollbackAsync(TestContext.Current.CancellationToken);

        await using var sql = new SqlConnection(host.ConnectionString);
        await sql.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = sql.CreateCommand();
        command.CommandText =
            """
            SELECT
                (SELECT COUNT(*) FROM [engagement].[DiscountReservations]),
                (SELECT ReservedUsageCount FROM [engagement].[Discounts] WHERE Id = @Id);
            """;
        command.Parameters.AddWithValue("@Id", discountId);
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        Assert.True(await reader.ReadAsync(TestContext.Current.CancellationToken));
        Assert.Equal(0, reader.GetInt32(0));
        Assert.Equal(0, reader.GetInt32(1));

        Result<DiscountReservationResponse> retried =
            await host.ReserveAsync(Guid.NewGuid(), productId, "cancel-retry");
        Assert.True(retried.IsSuccess, retried.IsFailure ? retried.Error.Code : "");
    }

    [Fact]
    public async Task Candidate_sql_statistics_are_recorded_without_loading_all_customers()
    {
        await using ReservationSqlHost host = await ReservationSqlHost.CreateAsync();
        Guid productId = Guid.NewGuid();
        Guid customerId = Guid.NewGuid();
        Guid matchId = await host.InsertProductDiscountAsync("STAT-1", productId, usageLimit: 0);
        await host.InsertUnrelatedRunningDiscountsAsync(200);
        await host.InsertDiscountCustomersAsync(matchId, customerId, extraCustomers: 50);

        await using var sql = new SqlConnection(host.ConnectionString);
        await sql.OpenAsync(TestContext.Current.CancellationToken);
        var messages = new List<string>();
        await using EngagementSchemeReaderFixture schemeReader = await EngagementSchemeReaderFixture.CreateAsync(host.ConnectionString, messages);

        IReadOnlyList<DiscountCandidate> candidates = await schemeReader.Schemes.LoadRunningAsync(
            DateTime.UtcNow,
            excludeRequiresCode: false,
            scope: new DiscountSchemeScope(
                [productId],
                [],
                customerId,
                [],
                [],
                [],
                FilterAudienceCategories: true),
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Contains(candidates, candidate => candidate.Scheme.Id == matchId);
        Assert.True(candidates.Count < 20, $"Scoped load returned {candidates.Count} candidates.");
        DiscountCandidate matched = candidates.Single(candidate => candidate.Scheme.Id == matchId);
        Assert.True(matched.HasCustomerRestrictions);
        Assert.True(matched.CustomerMatched);
        Assert.True(matched.CustomerIds.Count <= 1, $"Loaded {matched.CustomerIds.Count} discount customers.");

        await using var countCommand = sql.CreateCommand();
        countCommand.CommandText = "SELECT COUNT(*) FROM [engagement].[DiscountCustomers];";
        int storedCustomers = (int)(await countCommand.ExecuteScalarAsync(TestContext.Current.CancellationToken) ?? 0);
        Assert.True(storedCustomers >= 51, $"Expected stored customers, found {storedCustomers}.");

        Assert.NotEmpty(messages);
        string statistics = string.Join(" | ", messages);
        WriteMetric($"CANDIDATE_STATS customersStored={storedCustomers} loadedCustomers={matched.CustomerIds.Count} candidates={candidates.Count}");
        WriteMetric($"CANDIDATE_SQL_MESSAGES {statistics}");
    }

    private static void WriteMetric(string line)
    {
        string path = Path.Combine(Path.GetTempPath(), "orderpro-discount-metrics.txt");
        File.AppendAllText(path, line + Environment.NewLine);
        Console.WriteLine(line);
    }

    private static long Percentile(List<long> sorted, double percentile)
    {
        if (sorted.Count == 0)
        {
            return 0;
        }

        int index = (int)Math.Ceiling(percentile * sorted.Count) - 1;
        return sorted[Math.Clamp(index, 0, sorted.Count - 1)];
    }

    private sealed class ReservationSqlHost : IAsyncDisposable
    {
        private readonly ServiceProvider provider;
        private readonly string database;
        private readonly string server;
        private readonly EngagementSqlReadPrincipal principal;

        private ReservationSqlHost(ServiceProvider provider, string connectionString, string database, string server, EngagementSqlReadPrincipal principal)
        {
            this.provider = provider;
            ConnectionString = connectionString;
            this.database = database;
            this.server = server;
            this.principal = principal;
        }

        public string ConnectionString { get; }

        public static async Task<ReservationSqlHost> CreateAsync()
        {
            string? server = Environment.GetEnvironmentVariable("ORDERPRO_ENGAGEMENT_TEST_SQLSERVER");
            if (string.IsNullOrWhiteSpace(server))
            {
                Assert.Skip("ORDERPRO_ENGAGEMENT_TEST_SQLSERVER is not set.");
            }

            string database = $"OrderPro_Engagement_Reserve_{Guid.NewGuid():N}";
            var builder = new SqlConnectionStringBuilder(server) { InitialCatalog = database };
            var principal = new EngagementSqlReadPrincipal(server, database);
            await principal.CreateAsync(TestContext.Current.CancellationToken);
            IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ConnectionStrings:WriteDatabase"] = builder.ConnectionString,
                    ["ConnectionStrings:ReadDatabase"] = principal.ConnectionString,
                    ["Engagement:Catalog:BaseUrl"] = "http://127.0.0.1/",
                    ["Engagement:Pricing:BaseUrl"] = "http://127.0.0.1/",
                    ["Engagement:Customers:BaseUrl"] = "http://127.0.0.1/"
                }).Build();
            ServiceProvider provider = new ServiceCollection()
                .AddLogging()
                .AddEngagementModule(configuration)
                .BuildServiceProvider();
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            EngagementDbContext db = scope.ServiceProvider.GetRequiredService<EngagementDbContext>();
            await db.Database.MigrateAsync(TestContext.Current.CancellationToken);
            await principal.GrantAsync(TestContext.Current.CancellationToken);
            return new ReservationSqlHost(provider, builder.ConnectionString, database, server, principal);
        }

        public async Task<Guid> InsertProductDiscountAsync(string code, Guid productId, int usageLimit)
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            IDiscountCommandRepository discounts = scope.ServiceProvider.GetRequiredService<IDiscountCommandRepository>();
            Result<Discount> created = Discount.Create(
                code,
                code,
                DiscountCategory.Product,
                PromotionValueKind.Percent,
                10,
                0,
                0,
                0,
                false,
                false,
                1,
                usageLimit,
                null,
                null,
                DateTime.UtcNow);
            Assert.True(created.IsSuccess, created.IsFailure ? created.Error.Code : "");
            Assert.True(created.Value.ReplaceTargets([productId], [], [], [], [], []).IsSuccess);
            discounts.Add(created.Value);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(TestContext.Current.CancellationToken);
            return created.Value.Id;
        }

        public async Task MeasureLegacyRunningLoadAsync(int catalogSize)
        {
            var samples = new List<long>();
            int loaded = 0;
            int customers = 0;
            for (int i = 0; i < 4; i++)
            {
                await using AsyncServiceScope scope = provider.CreateAsyncScope();
                IDiscountCommandRepository discounts = scope.ServiceProvider.GetRequiredService<IDiscountCommandRepository>();
                var watch = Stopwatch.StartNew();
                IReadOnlyList<Discount> running =
                    await discounts.GetRunningForUpdateAsync(DateTime.UtcNow, TestContext.Current.CancellationToken);
                watch.Stop();
                loaded = running.Count;
                customers = running.Sum(discount => discount.Customers.Count);
                if (i > 0)
                {
                    samples.Add(watch.ElapsedMilliseconds);
                }
            }

            samples.Sort();
            WriteMetric(
                $"LEGACY_LOAD catalog={catalogSize} loaded={loaded} customers={customers} min={samples[0]} median={samples[samples.Count / 2]} max={samples[^1]}");
        }

        public async Task MeasureCandidateLoadAsync(Guid productId, Guid matchId, int catalogSize)
        {
            await using AsyncServiceScope queryScope = provider.CreateAsyncScope();
            IDiscountSchemeQueryRepository schemes = queryScope.ServiceProvider.GetRequiredService<IDiscountSchemeQueryRepository>();
            var samples = new List<long>();
            IReadOnlyList<DiscountCandidate> last = [];
            for (int i = 0; i < 6; i++)
            {
                var watch = Stopwatch.StartNew();
                last = await schemes.LoadRunningAsync(
                    DateTime.UtcNow,
                    excludeRequiresCode: false,
                    scope: new DiscountSchemeScope(
                        [productId],
                        [],
                        Guid.NewGuid(),
                        [],
                        [],
                        [],
                        FilterAudienceCategories: true),
                    cancellationToken: TestContext.Current.CancellationToken);
                watch.Stop();
                if (i > 0)
                {
                    samples.Add(watch.ElapsedMilliseconds);
                }
            }

            samples.Sort();
            WriteMetric(
                $"CANDIDATE_AFTER catalog={catalogSize} candidates={last.Count} min={samples[0]} median={samples[samples.Count / 2]} max={samples[^1]} p95={Percentile(samples, 0.95)}");
            Assert.Contains(last, candidate => candidate.Scheme.Id == matchId);
            Assert.True(last.Count < 50, $"Catalog {catalogSize} returned {last.Count} candidates.");
        }

        public async Task<Result<DiscountReservationResponse>> TransitionAsync(
            Guid reservationId,
            bool commit,
            string idempotencyKey)
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            var handler = new TransitionDiscountReservationCommandHandler(
                scope.ServiceProvider.GetRequiredService<IDiscountCommandRepository>(),
                scope.ServiceProvider.GetRequiredService<IDiscountReservationCommandRepository>(),
                scope.ServiceProvider.GetRequiredService<IDiscountUsageCommandRepository>(),
                new TestClock(DateTime.UtcNow),
                scope.ServiceProvider.GetRequiredService<IUnitOfWork>());
            return await handler.Handle(
                new TransitionDiscountReservationCommand(reservationId, idempotencyKey, commit),
                TestContext.Current.CancellationToken);
        }

        public async Task InsertUnrelatedRunningDiscountsAsync(int count)
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            IDiscountCommandRepository discounts = scope.ServiceProvider.GetRequiredService<IDiscountCommandRepository>();
            for (int i = 0; i < count; i++)
            {
                Result<Discount> created = Discount.Create(
                    $"UNREL-{i:0000}",
                    $"UNREL-{i:0000}",
                    DiscountCategory.Product,
                    PromotionValueKind.Percent,
                    5,
                    0,
                    0,
                    0,
                    false,
                    false,
                    1,
                    0,
                    null,
                    null,
                    DateTime.UtcNow);
                Assert.True(created.IsSuccess);
                Assert.True(created.Value.ReplaceTargets([Guid.NewGuid()], [], [], [], [], []).IsSuccess);
                discounts.Add(created.Value);
            }

            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        public Task<Result<DiscountReservationResponse>> ReserveAsync(
            Guid orderId,
            Guid productId,
            string idempotencyKey) =>
            ReserveAsync(orderId, productId, idempotencyKey, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

        public Task<Result<DiscountReservationResponse>> ReserveCancellableAsync(
            Guid orderId,
            Guid productId,
            string idempotencyKey,
            CancellationToken cancellationToken) =>
            ReserveAsync(
                orderId,
                productId,
                idempotencyKey,
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                cancellationToken);

        public Task<Result<DiscountReservationResponse>> ReserveAsync(
            Guid orderId,
            Guid productId,
            string idempotencyKey,
            Guid customerId,
            Guid itemId,
            Guid paymentMethodId) =>
            ReserveAsync(
                orderId,
                productId,
                idempotencyKey,
                customerId,
                itemId,
                paymentMethodId,
                TestContext.Current.CancellationToken);

        public async Task InsertDiscountCustomersAsync(Guid discountId, Guid matchedCustomerId, int extraCustomers)
        {
            await using var sql = new SqlConnection(ConnectionString);
            await sql.OpenAsync(TestContext.Current.CancellationToken);
            await using var command = sql.CreateCommand();
            command.CommandText =
                """
                INSERT INTO [engagement].[DiscountCustomers] (Id, DiscountId, CustomerId)
                VALUES (@Id, @DiscountId, @CustomerId);
                """;
            var id = command.Parameters.Add("@Id", System.Data.SqlDbType.UniqueIdentifier);
            command.Parameters.Add("@DiscountId", System.Data.SqlDbType.UniqueIdentifier).Value = discountId;
            var customer = command.Parameters.Add("@CustomerId", System.Data.SqlDbType.UniqueIdentifier);
            id.Value = Guid.NewGuid();
            customer.Value = matchedCustomerId;
            await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
            for (int i = 0; i < extraCustomers; i++)
            {
                id.Value = Guid.NewGuid();
                customer.Value = Guid.NewGuid();
                await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
            }
        }

        public async Task<Result<DiscountReservationResponse>> ReserveAsync(
            Guid orderId,
            Guid productId,
            string idempotencyKey,
            Guid customerId,
            Guid itemId,
            Guid paymentMethodId,
            CancellationToken cancellationToken)
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            var handler = new ReserveDiscountsCommandHandler(
                scope.ServiceProvider.GetRequiredService<IDiscountCommandRepository>(),
                scope.ServiceProvider.GetRequiredService<IDiscountReservationCommandRepository>(),
                new TestClock(DateTime.UtcNow),
                scope.ServiceProvider.GetRequiredService<IUnitOfWork>(),
                scope.ServiceProvider.GetRequiredService<IDiscountSchemeQueryRepository>(),
                NullLogger<ReserveDiscountsCommandHandler>.Instance);
            return await handler.Handle(
                new ReserveDiscountsCommand(
                    orderId,
                    idempotencyKey,
                    new QuoteDiscountsInput(
                        customerId,
                        [],
                        [],
                        paymentMethodId,
                        [],
                        [new QuoteDiscountLine(itemId, productId, null, 2, 10_000, 1, [])])),
                cancellationToken);
        }

        public async ValueTask DisposeAsync()
        {
            await provider.DisposeAsync();
            var master = new SqlConnectionStringBuilder(server) { InitialCatalog = "master" };
            await using var connection = new SqlConnection(master.ConnectionString);
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText =
                $"""
                IF DB_ID(@name) IS NOT NULL
                BEGIN
                    ALTER DATABASE [{database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                    DROP DATABASE [{database}];
                END
                """;
            command.Parameters.AddWithValue("@name", database);
            await command.ExecuteNonQueryAsync();
            await principal.DisposeAsync();
        }

        private sealed class TestClock(DateTime now) : IDateTimeProvider
        {
            public DateTime UtcNow => now;
            public DateTime Now => now;
        }
    }
}
