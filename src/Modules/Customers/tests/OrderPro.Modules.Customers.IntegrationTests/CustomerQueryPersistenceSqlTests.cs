using System.Data.Common;
using System.Diagnostics;
using Dapper;
using MediatR;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Queries;
using OrderPro.Modules.Customers.Application.Customers.Queries.Access;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetAccessibleCustomers;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomer;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomers;
using OrderPro.Modules.Customers.Application.Customers.Queries.SearchCustomers;
using OrderPro.Modules.Customers.Bootstrapper;
using OrderPro.Modules.Customers.Infrastructure;
using OrderPro.Modules.Customers.Infrastructure.Database;
using OrderPro.Modules.Customers.Domain.Customers;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed class CustomerQueryPersistenceSqlTests
{
    private static readonly Guid First = new("00000000-0000-0000-0000-000000000001");
    private static readonly Guid Member = new("00000000-0000-0000-0000-000000000010");

    [Fact]
    public void Search_normalization_is_explicit_and_retains_raw_text()
    {
        const string input = " كِي‌ان ۱۲٣ ";
        var term = new QuerySearchTerm(input);
        Assert.Equal(input, term.Raw);
        Assert.Equal("کیان123", term.NormalizeCollapsed());
        Assert.False(new PaginatedResult<int>([], int.MaxValue, 100, 1).HasNextPage);
    }

    [Fact]
    public void Registration_rejects_duplicate_and_foreign_marker()
    {
        using var configuration = new ConfigurationManager();
        var services = new ServiceCollection();
        services.AddModuleReadPersistence<CustomersQueryModule>(
            configuration, "Customers", "customers", typeof(CustomersDbContext).Assembly);

        ServiceDescriptor repository = Assert.Single(services, s => s.ServiceType == typeof(ICustomerQueryRepository));
        Assert.Equal(ServiceLifetime.Scoped, repository.Lifetime);
        Assert.Throws<InvalidOperationException>(() => services.AddModuleReadPersistence<CustomersQueryModule>(
            configuration, "Customers", "customers", typeof(CustomersDbContext).Assembly));
        Assert.Throws<InvalidOperationException>(() => services.AddModuleReadPersistence<CustomerQueryPersistenceSqlTests>(
            configuration, "Customers", "customers", typeof(CustomersDbContext).Assembly));

        var explicitServices = new ServiceCollection();
        explicitServices.AddScoped<ICustomerQueryRepository>(_ => throw new InvalidOperationException());
        Assert.Throws<InvalidOperationException>(() => explicitServices.AddModuleReadPersistence<CustomersQueryModule>(
            configuration, "Customers", "customers", typeof(CustomersDbContext).Assembly));
        explicitServices.AddModuleReadPersistence<CustomersQueryModule>(
            configuration, "Customers", "customers", typeof(CustomersDbContext).Assembly, scanRepositories: false);
        Assert.Single(explicitServices, s => s.ServiceType == typeof(ICustomerQueryRepository));
    }

    [Fact]
    public async Task Pilot_preserves_detail_scope_count_sort_and_cursor_on_sql_server()
    {
        string? database = Environment.GetEnvironmentVariable("ORDERPRO_READ_TEST_SQL");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(database), "Requires a disposable SQL Server test connection with CREATE DATABASE permission.");
        CancellationToken ct = TestContext.Current.CancellationToken;
        string databaseName = "OrderProReadTest_" + Guid.NewGuid().ToString("N");
        var settings = new SqlConnectionStringBuilder(database) { InitialCatalog = "master", Pooling = false };
        await using var master = new SqlConnection(settings.ConnectionString);
        await master.OpenAsync(ct);
        await master.ExecuteAsync(new CommandDefinition($"CREATE DATABASE [{databaseName}]", cancellationToken: ct));

        try
        {
            settings.InitialCatalog = databaseName;
            await SeedAsync(settings.ConnectionString, ct);
            using var configuration = new ConfigurationManager();
            configuration["ConnectionStrings:ReadDatabase"] = CustomersSqlFixture.ReadConnectionString(databaseName);
            configuration["ConnectionStrings:WriteDatabase"] = settings.ConnectionString;
            configuration["Customers:ReadPersistence:CommandTimeoutSeconds"] = "1";
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddApplication([typeof(ICustomerQueryRepository).Assembly]);
            services.AddCustomersModule(configuration);
            services.AddKeyedScoped<IDbConnectionFactory>(typeof(CustomersQueryModule),
                (_, _) => new TestReadConnectionFactory(settings.ConnectionString));
            await using ServiceProvider provider = services.BuildServiceProvider();
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            ICustomerQueryRepository repository = scope.ServiceProvider.GetRequiredService<ICustomerQueryRepository>();

            CustomerResponse? detail = await repository.GetByIdAsync(First, ct);
            Assert.NotNull(detail);
            Assert.Equal(75.25m, detail.RemainingCredit);
            Assert.Equal(8, Convert.FromBase64String(detail.RowVersion).Length);
            Assert.Null(await repository.GetByIdAsync(Guid.Empty, ct));
            ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();
            Result<CustomerResponse> missing = await sender.Send(new GetCustomerQuery(Guid.Empty), ct);
            Assert.Equal(CustomerErrors.NotFound(Guid.Empty).Code, missing.Error.Code);

            AccessibleCustomerResponse accessible = Assert.Single(await repository.GetAccessibleAsync(Member, null, ct));
            Assert.Equal(First, accessible.Id);
            Assert.Empty(await repository.GetAccessibleAsync(Guid.Empty, null, ct));

            var filter = new CustomerPageFilter(1, 1, "", null, null, null, null, false, "createdAt", true);
            PaginatedResult<CustomerItemResponse> page = await repository.GetPageAsync(filter, ct);
            Assert.Equal(2, page.TotalCount);
            Assert.True(page.HasNextPage);
            Assert.Equal("B", Assert.Single(page.Items).Code);
            Assert.Empty((await repository.GetPageAsync(filter with { Page = int.MaxValue }, ct)).Items);
            Assert.Equal(3, (await repository.GetPageAsync(filter with { IncludeDeleted = true }, ct)).TotalCount);

            var searchScope = new CustomerSearchScope(Member, CanReadDirectory: true);
            SearchCustomersResponse rawSearch = await repository.SearchAsync(searchScope, "كيان", null, 2, false, ct);
            Assert.Equal(First, Assert.Single(rawSearch.Items).Id);
            Assert.Empty((await repository.SearchAsync(searchScope, "' OR 1=1 --", null, 10, false, ct)).Items);
            SearchCustomersResponse firstPage = await repository.SearchAsync(searchScope, null, null, 1, false, ct);
            Assert.True(firstPage.HasNextPage);
            SearchCustomersResponse secondPage = await repository.SearchAsync(
                searchScope, null, CustomerSearchCursor.Decode(firstPage.NextCursor), 1, false, ct);
            Assert.Equal(First, Assert.Single(secondPage.Items).Id);
            Assert.False(secondPage.HasNextPage);

            IDapperQueryExecutor<CustomersQueryModule> executor =
                scope.ServiceProvider.GetRequiredService<IDapperQueryExecutor<CustomersQueryModule>>();
            Assert.Equal(databaseName, await executor.ExecuteScalarAsync<string>(
                QueryConsistency.Eventual, "Customers.ReadRoute", "SELECT DB_NAME();", null, ct));
            Assert.Equal(databaseName, await executor.ExecuteScalarAsync<string>(
                QueryConsistency.Strong, "Customers.GetCurrentCustomerAccess", "SELECT DB_NAME();", null, ct));
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => executor.ExecuteScalarAsync<int>(
                default, "Customers.UnknownConsistency", "SELECT 1;", null, ct));

            const string rawSearchText = " كِي‌ان ۱۲٣ ";
            var named = new Dictionary<string, object?>
            {
                ["StoreName"] = new QuerySearchTerm(rawSearchText),
                ["ExactCode"] = rawSearchText
            };
            const string normalizationQueryId = "Customers.GetVendorBranchAccessRequests";
            Assert.Equal("کیان123", await executor.ExecuteScalarAsync<string>(
                QueryConsistency.Eventual, normalizationQueryId, "SELECT @StoreName;", named, ct));
            Assert.Equal(rawSearchText, await executor.ExecuteScalarAsync<string>(
                QueryConsistency.Eventual, normalizationQueryId, "SELECT @ExactCode;", named, ct));
            await Assert.ThrowsAsync<InvalidOperationException>(() => executor.ExecuteScalarAsync<string>(
                QueryConsistency.Eventual, "Customers.UnapprovedSearch", "SELECT @StoreName;", named, ct));
            named["ExactCode"] = new QuerySearchTerm(rawSearchText);
            await Assert.ThrowsAsync<InvalidOperationException>(() => executor.ExecuteScalarAsync<string>(
                QueryConsistency.Eventual, normalizationQueryId, "SELECT @ExactCode;", named, ct));
            Assert.Equal(2, await executor.ExecuteScalarAsync<int>(
                QueryConsistency.Eventual, "Customers.Scalar", "SELECT COUNT(*) FROM [customers].Customers WHERE IsDeleted = 0;", null, ct));
            await using DbConnection readOnlyConnection = await new TestReadConnectionFactory(settings.ConnectionString).OpenConnectionAsync(ct);
            Assert.Equal(0, await readOnlyConnection.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT HAS_PERMS_BY_NAME(N'customers.Customers', N'OBJECT', N'UPDATE');", cancellationToken: ct)));
            await Assert.ThrowsAsync<ArgumentException>(() => executor.ExecuteScalarAsync<int>(
                QueryConsistency.Eventual, "Catalog.WrongOwner", "SELECT 1;", null, ct));
            SqlException forbidden = await Assert.ThrowsAsync<SqlException>(() => readOnlyConnection.QueryAsync<int>(
                new CommandDefinition("SELECT Id FROM [other].Items;", cancellationToken: ct)));
            Assert.Equal(229, forbidden.Number);
            await readOnlyConnection.DisposeAsync();
            Activity? timeoutActivity = null;
            Activity? cancelActivity = null;
            using var listener = new ActivityListener
            {
                ShouldListenTo = source => source.Name == "OrderPro.ReadPersistence",
                Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
                ActivityStopped = activity =>
                {
                    if (activity.OperationName == "Customers.Timeout")
                    {
                        timeoutActivity = activity;
                    }
                    else if (activity.OperationName == "Customers.CancelMapped")
                    {
                        cancelActivity = activity;
                    }
                }
            };
            ActivitySource.AddActivityListener(listener);
            await using var blocker = new SqlConnection(settings.ConnectionString);
            await blocker.OpenAsync(ct);
            await using DbTransaction transaction = await blocker.BeginTransactionAsync(ct);
            await blocker.ExecuteAsync(new CommandDefinition(
                "UPDATE [customers].Customers SET Code = Code WHERE Id = @First;",
                new { First }, transaction, cancellationToken: ct));
            SqlException timeout = await Assert.ThrowsAsync<SqlException>(() => executor.QueryAsync<Guid>(
                QueryConsistency.Eventual, "Customers.Timeout", "SELECT Id FROM [customers].Customers WITH (READCOMMITTEDLOCK) WHERE Id = @First;", new { First }, ct));
            Assert.Equal(PersistenceFailure.Timeout, PersistenceExceptionClassifier.Classify(timeout).Kind);
            Assert.NotNull(timeoutActivity);
            Assert.Equal("Timeout", timeoutActivity.GetTagItem("orderpro.query.failure"));
            Assert.Equal(ActivityStatusCode.Error, timeoutActivity.Status);
            using var inFlight = CancellationTokenSource.CreateLinkedTokenSource(ct);
            inFlight.CancelAfter(TimeSpan.FromMilliseconds(150));
            Exception? cancellation = await Record.ExceptionAsync(() => executor.QueryMappedAsync<int, int, int>(
                QueryConsistency.Eventual, "Customers.CancelMapped", "SELECT 1 AS Id, 2 AS Id FROM [customers].Customers WITH (READCOMMITTEDLOCK) WHERE Id = @First;",
                new { First }, static (first, second) => first + second, "Id", inFlight.Token));
            Assert.True(inFlight.IsCancellationRequested);
            Assert.True(cancellation is OperationCanceledException or SqlException { Number: 0 }, cancellation?.Message);
            Assert.Equal("Cancellation", cancelActivity?.GetTagItem("orderpro.query.failure"));
            await transaction.RollbackAsync(ct);
            using var canceled = new CancellationTokenSource();
            await canceled.CancelAsync();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => executor.QueryAsync<int>(
                QueryConsistency.Eventual, "Customers.Cancel", "SELECT 1;", null, canceled.Token));

            await blocker.CloseAsync();
            await master.ExecuteAsync(new CommandDefinition($"ALTER DATABASE [{databaseName}] SET READ_ONLY;", cancellationToken: ct));
            Assert.Equal(1, await executor.ExecuteScalarAsync<int>(
                QueryConsistency.Eventual, "Customers.EventualOnReadOnly", "SELECT 1;", null, ct));
            InvalidOperationException primaryRequired = await Assert.ThrowsAsync<InvalidOperationException>(
                () => executor.ExecuteScalarAsync<int>(
                    QueryConsistency.Strong, "Customers.StrongOnReadOnly", "SELECT 1;", null, ct));
            Assert.Contains("primary database", primaryRequired.Message, StringComparison.Ordinal);
        }
        finally
        {
            await master.ExecuteAsync(new CommandDefinition($"DROP DATABASE [{databaseName}]"));
        }
    }

    private static async Task SeedAsync(string connectionString, CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            """
            EXEC('CREATE SCHEMA [customers]');
            EXEC('CREATE SCHEMA [other]');
            CREATE USER [OrderProTestRead] WITHOUT LOGIN;
            CREATE TABLE [other].Items (Id int);
            CREATE TABLE [customers].Customers (
              Id uniqueidentifier PRIMARY KEY, Code nvarchar(10) NOT NULL, Name nvarchar(80) NOT NULL,
              FirstName nvarchar(80) NOT NULL DEFAULT '', LastName nvarchar(80) NOT NULL DEFAULT '',
              NationalCode nvarchar(20) NOT NULL DEFAULT '', EconomicCode nvarchar(20) NOT NULL DEFAULT '',
              RegistrationNumber nvarchar(20) NOT NULL DEFAULT '', Phone nvarchar(20) NOT NULL DEFAULT '',
              Address nvarchar(80) NOT NULL DEFAULT '', PostalCode nvarchar(20) NOT NULL DEFAULT '',
              OutSourceID nvarchar(20) NOT NULL DEFAULT '', OutSourceStatusID nvarchar(20) NOT NULL DEFAULT '',
              OutSourceCompanyID int NULL, CreditLimit decimal(18,2) NOT NULL DEFAULT 100.50,
              CurrentCredit decimal(18,2) NOT NULL DEFAULT 25.25, IsActive bit NOT NULL DEFAULT 1,
              IsDeleted bit NOT NULL DEFAULT 0, CreatedAt datetime2 NOT NULL, RowVersion rowversion NOT NULL
            );
            CREATE TABLE [customers].CustomerMemberships (CustomerId uniqueidentifier, UserId uniqueidentifier);
            CREATE TABLE [customers].CustomerCategories (Id uniqueidentifier PRIMARY KEY, Name nvarchar(80), Color nvarchar(80), IsActive bit);
            CREATE TABLE [customers].CustomerCategoryMemberships (CustomerId uniqueidentifier, CategoryId uniqueidentifier);
            CREATE TABLE [customers].Stores (Id uniqueidentifier, CustomerId uniqueidentifier, IsActive bit);
            CREATE TABLE [customers].StoreAccessGrants (CustomerId uniqueidentifier, UserId uniqueidentifier, StoreId uniqueidentifier);
            CREATE TABLE [customers].StoreVendorBranches (StoreId uniqueidentifier, VendorId uniqueidentifier, VendorBranchId uniqueidentifier);
            INSERT [customers].Customers (Id, Code, Name, CreatedAt, IsDeleted) VALUES
              (@First, 'A', N'كيان', '20260101', 0),
              ('00000000-0000-0000-0000-000000000002', 'B', N'دیگر', '20260201', 0),
              ('00000000-0000-0000-0000-000000000003', 'D', N'حذف', '20260301', 1);
            INSERT [customers].CustomerMemberships VALUES
              (@First, @Member), ('00000000-0000-0000-0000-000000000003', @Member);
            GRANT SELECT ON SCHEMA::[customers] TO [OrderProTestRead];
            """,
            new { First, Member }, cancellationToken: cancellationToken));
    }

    internal sealed class TestReadConnectionFactory(string connectionString) : IDbConnectionFactory
    {
        public async ValueTask<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
        {
            DbConnection connection = await new DbConnectionFactory(connectionString).OpenConnectionAsync(cancellationToken);
            try
            {
                await connection.ExecuteAsync(new CommandDefinition(
                    "EXECUTE AS USER = 'OrderProTestRead';", cancellationToken: cancellationToken));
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
