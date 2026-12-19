using System.Diagnostics;
using System.Data.Common;
using System.Text.Json;
using Dapper;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OrderPro.Api.Middleware;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Presentation.Results;

namespace OrderPro.ArchitectureTests.Http;

public sealed class PersistenceExceptionResponseTests
{
    [Theory]
    [InlineData(true, StatusCodes.Status409Conflict)]
    [InlineData(false, StatusCodes.Status500InternalServerError)]
    public async Task Wrapped_ef_errors_return_a_safe_response(bool concurrency, int expectedStatus)
    {
        DbUpdateException error = concurrency
            ? new DbUpdateConcurrencyException("private database detail")
            : new DbUpdateException("private database detail");

        await AssertResponse(new RetryLimitExceededException("private database detail", error), expectedStatus);
    }

    [Theory]
    [InlineData(2601, PersistenceFailure.UniqueConstraint, StatusCodes.Status409Conflict)]
    [InlineData(2627, PersistenceFailure.UniqueConstraint, StatusCodes.Status409Conflict)]
    [InlineData(547, PersistenceFailure.Constraint, StatusCodes.Status500InternalServerError)]
    [InlineData(-2, PersistenceFailure.Timeout, StatusCodes.Status503ServiceUnavailable)]
    [InlineData(208, PersistenceFailure.Unexpected, StatusCodes.Status500InternalServerError)]
    public async Task Direct_dapper_and_wrapped_ef_errors_use_the_same_classification(
        int number, PersistenceFailure expectedFailure, int expectedStatus)
    {
        string? database = Environment.GetEnvironmentVariable("ORDERPRO_PERSISTENCE_TEST_SQL");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(database), "Requires a disposable SQL Server test connection.");
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using var connection = new SqlConnection(database);
        await connection.OpenAsync(ct);
        string sql = number switch
        {
            2601 => "CREATE TABLE #items (Id int); CREATE UNIQUE INDEX IX_test ON #items (Id); INSERT #items VALUES (1), (1);",
            2627 => "CREATE TABLE #items (Id int PRIMARY KEY); INSERT #items VALUES (1), (1);",
            547 => "CREATE TABLE #items (Id int CHECK (Id > 0)); INSERT #items VALUES (-1);",
            -2 => "WAITFOR DELAY '00:00:10';",
            208 => "SELECT Id FROM #missing;",
            _ => throw new ArgumentOutOfRangeException(nameof(number))
        };
        var command = new CommandDefinition(sql, commandTimeout: 2, cancellationToken: ct);
        SqlException error = await Assert.ThrowsAsync<SqlException>(() => connection.ExecuteAsync(command));
        var wrapped = new DbUpdateException("private database detail", error);
        PersistenceFailureInfo direct = PersistenceExceptionClassifier.Classify(error);
        PersistenceFailureInfo ef = PersistenceExceptionClassifier.Classify(wrapped);

        Assert.Equal(expectedFailure, direct.Kind);
        Assert.Equal(number, direct.ProviderErrorNumber);
        Assert.Equal(direct.Kind, ef.Kind);
        Assert.Equal(direct.ProviderErrorNumber, ef.ProviderErrorNumber);
        await AssertResponse(error, expectedStatus, providerNumber: number);
        await AssertResponse(wrapped, expectedStatus, providerNumber: number);
    }

    [Fact]
    public async Task Application_timeout_and_unknown_failure_have_distinct_statuses()
    {
        await AssertResponse(new TimeoutException("private database detail"), StatusCodes.Status503ServiceUnavailable);
        await AssertResponse(new InvalidOperationException("private database detail"),
            StatusCodes.Status500InternalServerError, accept: "text/plain");
    }

    [Fact]
    public async Task Foreign_key_violation_uses_the_same_ambiguous_constraint_category()
    {
        string? database = Environment.GetEnvironmentVariable("ORDERPRO_PERSISTENCE_TEST_SQL");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(database), "Requires a disposable SQL Server test connection.");
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using var connection = new SqlConnection(database);
        await connection.OpenAsync(ct);
        await using DbTransaction transaction = await connection.BeginTransactionAsync(ct);
        var command = new CommandDefinition(
            """
            CREATE TABLE dbo.OrderProTestConstraintParent (Id int PRIMARY KEY);
            CREATE TABLE dbo.OrderProTestConstraintChild (
                ParentId int REFERENCES dbo.OrderProTestConstraintParent(Id));
            INSERT dbo.OrderProTestConstraintChild VALUES (1);
            """,
            transaction: transaction, cancellationToken: ct);
        SqlException error = await Assert.ThrowsAsync<SqlException>(() => connection.ExecuteAsync(command));
        await transaction.RollbackAsync(ct);

        PersistenceFailureInfo failure = PersistenceExceptionClassifier.Classify(error);
        Assert.Equal(PersistenceFailure.Constraint, failure.Kind);
        Assert.Equal(547, failure.ProviderErrorNumber);
        await AssertResponse(error, StatusCodes.Status500InternalServerError, providerNumber: 547);
    }

    [Theory]
    [InlineData(1205)]
    [InlineData(1222)]
    public async Task Lock_failures_use_real_sql_server_numbers(int expectedNumber)
    {
        string? database = Environment.GetEnvironmentVariable("ORDERPRO_PERSISTENCE_TEST_SQL");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(database), "Requires a disposable SQL Server test connection.");
        CancellationToken ct = TestContext.Current.CancellationToken;
        var settings = new SqlConnectionStringBuilder(database) { Pooling = false };
        await using var owner = new SqlConnection(settings.ConnectionString);
        await using var contender = new SqlConnection(settings.ConnectionString);
        await owner.OpenAsync(ct);
        await contender.OpenAsync(ct);
        // Connection-scoped test objects disappear when the owning connections close.
        string suffix = Guid.NewGuid().ToString("N");
        string firstTable = $"##OrderProLockA{suffix}";
        string secondTable = $"##OrderProLockB{suffix}";
        await owner.ExecuteAsync(new CommandDefinition(
            $"CREATE TABLE {firstTable} (Value int); INSERT {firstTable} VALUES (0); " +
            $"CREATE TABLE {secondTable} (Value int); INSERT {secondTable} VALUES (0);", cancellationToken: ct));

        await using DbTransaction first = await owner.BeginTransactionAsync(ct);
        await using DbTransaction second = await contender.BeginTransactionAsync(ct);
        await owner.ExecuteAsync(new CommandDefinition(
            $"UPDATE {firstTable} SET Value = 1;", transaction: first, cancellationToken: ct));

        SqlException error;
        if (expectedNumber == 1205)
        {
            await contender.ExecuteAsync(new CommandDefinition(
                $"SET DEADLOCK_PRIORITY LOW; UPDATE {secondTable} SET Value = 1;", transaction: second, cancellationToken: ct));
#pragma warning disable CA2025 // The concurrent statement is awaited in finally before either connection is disposed.
            Task<int> blocked = owner.ExecuteAsync(new CommandDefinition(
                $"UPDATE {secondTable} SET Value = 2;", transaction: first, commandTimeout: 15, cancellationToken: ct));
#pragma warning restore CA2025
            try
            {
                error = await Assert.ThrowsAsync<SqlException>(() => contender.ExecuteAsync(new CommandDefinition(
                    $"UPDATE {firstTable} SET Value = 2;", transaction: second, commandTimeout: 15, cancellationToken: ct)));
            }
            finally
            {
                await blocked;
            }
        }
        else
        {
            error = await Assert.ThrowsAsync<SqlException>(() => contender.ExecuteAsync(new CommandDefinition(
                $"SET LOCK_TIMEOUT 100; UPDATE {firstTable} SET Value = 2;",
                transaction: second, cancellationToken: ct)));
            await second.RollbackAsync(ct);
        }

        await first.RollbackAsync(ct);
        PersistenceFailureInfo failure = PersistenceExceptionClassifier.Classify(error);
        Assert.Equal(PersistenceFailure.Transient, failure.Kind);
        Assert.Equal(expectedNumber, failure.ProviderErrorNumber);
        Assert.True(failure.IsTransient);
        await AssertResponse(error, StatusCodes.Status503ServiceUnavailable, providerNumber: expectedNumber);
    }

    [Fact]
    public async Task Disconnected_client_receives_no_problem_body()
    {
        using var source = new CancellationTokenSource();
        await source.CancelAsync();
        using var logs = new FailureLog();
        await using ServiceProvider services = CreateServices(logs);
        await using var body = new MemoryStream();
        var context = new DefaultHttpContext { RequestServices = services, RequestAborted = source.Token };
        context.Response.Body = body;

        await Execute(services, _ => Task.FromException(new OperationCanceledException(source.Token)))(context);

        Assert.Equal(StatusCodes.Status499ClientClosedRequest, context.Response.StatusCode);
        Assert.Equal(0, body.Length);
        Assert.Empty(logs.Entries);
    }

    [Fact]
    public async Task Connected_cancellation_is_not_logged_as_an_error()
    {
        var cancellation = new OperationCanceledException();
        Assert.Equal(PersistenceFailure.Cancellation, PersistenceExceptionClassifier.Classify(cancellation).Kind);
        await AssertResponse(cancellation, StatusCodes.Status503ServiceUnavailable, expectLog: false);
    }

    [Fact]
    public async Task Existing_business_result_keeps_its_error_code()
    {
        const string errorCode = "Catalog.Product.DuplicateSlug";
        using var logs = new FailureLog();
        await using ServiceProvider services = CreateServices(logs);
        await using var body = new MemoryStream();
        var context = new DefaultHttpContext { RequestServices = services };
        context.Response.Body = body;

        await Execute(services, http => ApiResults.Problem(
            Result.Failure(Error.Conflict(errorCode, "The slug already exists."))).ExecuteAsync(http))(context);

        Assert.Equal(StatusCodes.Status409Conflict, context.Response.StatusCode);
        body.Position = 0;
        using JsonDocument document = await JsonDocument.ParseAsync(body, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(errorCode, document.RootElement.GetProperty("title").GetString());
        Assert.Empty(logs.Entries);
    }

    private static async Task AssertResponse(
        Exception exception, int expectedStatus, string accept = "application/json",
        int? providerNumber = null, bool expectLog = true)
    {
        using var activity = new Activity("persistence-test");
        activity.SetIdFormat(ActivityIdFormat.W3C).Start();
        using var logs = new FailureLog();
        await using ServiceProvider services = CreateServices(logs);
        await using var body = new MemoryStream();
        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Headers.Accept = accept;
        context.Response.Body = body;

        await Execute(services, _ => Task.FromException(exception))(context);

        Assert.Equal(expectedStatus, context.Response.StatusCode);
        Assert.StartsWith("application/problem+json", context.Response.ContentType, StringComparison.OrdinalIgnoreCase);
        body.Position = 0;
        using JsonDocument document = await JsonDocument.ParseAsync(body, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(expectedStatus, document.RootElement.GetProperty("status").GetInt32());
        Assert.Equal(activity.TraceId.ToString(), document.RootElement.GetProperty("traceId").GetString());
        Assert.False(document.RootElement.TryGetProperty("detail", out _));
        Assert.DoesNotContain("private database detail", document.RootElement.GetRawText());
        if (!expectLog)
        {
            Assert.Empty(logs.Entries);
            return;
        }

        string entry = Assert.Single(logs.Entries);
        Assert.Contains(activity.TraceId.ToString(), entry);
        Assert.DoesNotContain("private database detail", entry);
        Assert.DoesNotContain(exception.Message, entry);
        if (providerNumber is int number)
        {
            Assert.Contains($"SQL error: {number}.", entry);
        }
    }

    private static ServiceProvider CreateServices(FailureLog logs)
    {
        var services = new ServiceCollection();
        services.AddLogging(builder => builder.AddProvider(logs));
        services.AddMetrics();
        services.AddSingleton(_ => new DiagnosticListener("PersistenceExceptionResponseTests"));
        services.AddExceptionHandler<GlobalExceptionHandler>();
        services.AddProblemDetails(options =>
            options.CustomizeProblemDetails = GlobalExceptionHandler.SetProblemDetailsTraceId);
        return services.BuildServiceProvider();
    }

    private static RequestDelegate Execute(IServiceProvider services, RequestDelegate endpoint)
    {
        var app = new ApplicationBuilder(services);
        app.UseExceptionHandler();
        app.Run(endpoint);
        return app.Build();
    }

    private sealed class FailureLog : ILoggerProvider, ILogger
    {
        public List<string> Entries { get; } = [];

        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Warning;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel))
            {
                Entries.Add(formatter(state, exception) + exception);
            }
        }

        public void Dispose()
        {
        }
    }
}
