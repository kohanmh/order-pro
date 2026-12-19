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
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetAccessibleCustomers;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomer;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomers;
using OrderPro.Modules.Customers.Application.Customers.Queries.SearchCustomers;
using OrderPro.Modules.Customers.Infrastructure;
using OrderPro.Modules.Customers.Infrastructure.Customers;
using OrderPro.Modules.Customers.Domain.Customers;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed class CustomerReadPersistenceSqlTests
{
    private static readonly Guid First = new("00000000-0000-0000-0000-000000000001");
    private static readonly Guid Member = new("00000000-0000-0000-0000-000000000010");

    [Fact]
    public void Search_normalization_is_explicit_and_retains_raw_text()
    {
        const string input = " كِي‌ان ۱۲٣ ";
        var term = new ReadSearchTerm(input);
        Assert.Equal(input, term.Raw);
        Assert.Equal("کیان123", term.NormalizeCollapsed());
        Assert.False(new PaginatedResult<int>([], int.MaxValue, 100, 1).HasNextPage);
    }

    [Fact]
    public void Registration_rejects_duplicate_and_foreign_marker()
    {
        using var configuration = new ConfigurationManager();
        var services = new ServiceCollection();
        services.AddModuleReadPersistence<CustomersReadModule>(
            configuration, "Customers", "customers", typeof(CustomersModule).Assembly);

        ServiceDescriptor repository = Assert.Single(services, s => s.ServiceType == typeof(ICustomerReadRepository));
        Assert.Equal(ServiceLifetime.Scoped, repository.Lifetime);
        Assert.Throws<InvalidOperationException>(() => services.AddModuleReadPersistence<CustomersReadModule>(
            configuration, "Customers", "customers", typeof(CustomersModule).Assembly));
        Assert.Throws<InvalidOperationException>(() => services.AddModuleReadPersistence<CustomerReadPersistenceSqlTests>(
            configuration, "Customers", "customers", typeof(CustomersModule).Assembly));

        var explicitServices = new ServiceCollection();
        explicitServices.AddScoped<ICustomerReadRepository>(_ => throw new InvalidOperationException());
        Assert.Throws<InvalidOperationException>(() => explicitServices.AddModuleReadPersistence<CustomersReadModule>(
            configuration, "Customers", "customers", typeof(CustomersModule).Assembly));
        explicitServices.AddModuleReadPersistence<CustomersReadModule>(
            configuration, "Customers", "customers", typeof(CustomersModule).Assembly, scanRepositories: false);
        Assert.Single(explicitServices, s => s.ServiceType == typeof(ICustomerReadRepository));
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
            configuration["ConnectionStrings:WriteDatabase"] = settings.ConnectionString;
            configuration["Customers:ReadPersistence:CommandTimeoutSeconds"] = "1";
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddApplication([typeof(ICustomerReadRepository).Assembly]);
            services.AddSingleton<IDbConnectionFactory>(new TestReadConnectionFactory(settings.ConnectionString));
            services.AddCustomersModule(configuration);
            await using ServiceProvider provider = services.BuildServiceProvider();
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            ICustomerReadRepository repository = scope.ServiceProvider.GetRequiredService<ICustomerReadRepository>();

            CustomerResponse? detail = await repository.GetByIdAsync(First, ct);
            Assert.NotNull(detail);
            Assert.Equal(75.25m, detail.RemainingCredit);
            Assert.Equal(8, Convert.FromBase64String(detail.RowVersion).Length);
            Assert.Null(await repository.GetByIdAsync(Guid.Empty, ct));
            ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();
            Result<CustomerResponse> missing = await sender.Send(new GetCustomerQuery(Guid.Empty), ct);
            Assert.Equal(CustomerErrors.NotFound(Guid.Empty).Code, missing.Error.Code);

            AccessibleCustomerResponse accessible = Assert.Single(await repository.GetAccessibleAsync(Member, ct));
            Assert.Equal(First, accessible.Id);
            Assert.Empty(await repository.GetAccessibleAsync(Guid.Empty, ct));

            var filter = new CustomerPageFilter(1, 1, "", null, null, null, null, false, "createdAt", true);
            PaginatedResult<CustomerItemResponse> page = await repository.GetPageAsync(filter, ct);
            Assert.Equal(2, page.TotalCount);
            Assert.True(page.HasNextPage);
            Assert.Equal("B", Assert.Single(page.Items).Code);
            Assert.Empty((await repository.GetPageAsync(filter with { Page = int.MaxValue }, ct)).Items);
            Assert.Equal(3, (await repository.GetPageAsync(filter with { IncludeDeleted = true }, ct)).TotalCount);

            SearchCustomersResponse rawSearch = await repository.SearchAsync("كيان", null, 2, false, ct);
            Assert.Equal(First, Assert.Single(rawSearch.Items).Id);
            Assert.Empty((await repository.SearchAsync("' OR 1=1 --", null, 10, false, ct)).Items);
            SearchCustomersResponse firstPage = await repository.SearchAsync(null, null, 1, false, ct);
            Assert.True(firstPage.HasNextPage);
            SearchCustomersResponse secondPage = await repository.SearchAsync(
                null, CustomerSearchCursor.Decode(firstPage.NextCursor), 1, false, ct);
            Assert.Equal(First, Assert.Single(secondPage.Items).Id);
            Assert.False(secondPage.HasNextPage);

            IDapperReadExecutor<CustomersReadModule> executor =
                scope.ServiceProvider.GetRequiredService<IDapperReadExecutor<CustomersReadModule>>();
            Assert.Equal(2, await executor.ExecuteScalarAsync<int>(
                "Customers.Scalar", "SELECT COUNT(*) FROM [customers].Customers WHERE IsDeleted = 0;", null, ct));
            Assert.Equal(0, await executor.ExecuteScalarAsync<int>(
                "Customers.ReadOnly", "SELECT HAS_PERMS_BY_NAME(N'customers.Customers', N'OBJECT', N'UPDATE');", null, ct));
            await Assert.ThrowsAsync<ArgumentException>(() => executor.ExecuteScalarAsync<int>(
                "Catalog.WrongOwner", "SELECT 1;", null, ct));
            SqlException forbidden = await Assert.ThrowsAsync<SqlException>(() => executor.QueryAsync<int>(
                "Customers.ReadScope", "SELECT Id FROM [other].Items;", null, ct));
            Assert.Equal(229, forbidden.Number);
            Activity? timeoutActivity = null;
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
                }
            };
            ActivitySource.AddActivityListener(listener);
            SqlException timeout = await Assert.ThrowsAsync<SqlException>(() => executor.QueryAsync<int>(
                "Customers.Timeout", "WAITFOR DELAY '00:00:05'; SELECT 1;", null, ct));
            Assert.Equal(PersistenceFailure.Timeout, PersistenceExceptionClassifier.Classify(timeout).Kind);
            Assert.NotNull(timeoutActivity);
            Assert.Equal("Timeout", timeoutActivity.GetTagItem("orderpro.query.failure"));
            Assert.Equal(ActivityStatusCode.Error, timeoutActivity.Status);
            using var canceled = new CancellationTokenSource();
            await canceled.CancelAsync();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => executor.QueryAsync<int>(
                "Customers.Cancel", "SELECT 1;", null, canceled.Token));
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
            CREATE TABLE [customers].CustomerCategoryMemberships (CustomerId uniqueidentifier, CategoryId uniqueidentifier);
            CREATE TABLE [customers].Stores (Id uniqueidentifier, CustomerId uniqueidentifier);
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

    private sealed class TestReadConnectionFactory(string connectionString) : IDbConnectionFactory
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
