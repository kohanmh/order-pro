using System.Reflection;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.Modules.Catalog.Bootstrapper;
using OrderPro.Modules.Customers.Bootstrapper;
using OrderPro.Modules.DataImport.Bootstrapper;
using OrderPro.Modules.DataImport.Infrastructure.Database;
using OrderPro.Modules.Pricing.Bootstrapper;

namespace OrderPro.Modules.DataImport.IntegrationTests;

internal sealed class DataImportSqlFixture : IAsyncDisposable
{
    private readonly string _suffix = Guid.NewGuid().ToString("N");
    private readonly SqlConnectionStringBuilder _admin;
    private readonly List<ConfigurationManager> _configurations = [];
    private readonly string _password = $"D!{Guid.NewGuid():N}a1";
    internal string Target => $"OrderProDataImport_{_suffix}";
    internal string Source => $"OrderProEtl_{_suffix}";
    private string SourceLogin => $"di_source_{_suffix}";
    private string TargetLogin => $"di_read_{_suffix}";
    internal string TargetConnection => new SqlConnectionStringBuilder(_admin.ConnectionString) { InitialCatalog = Target, Pooling = false }.ConnectionString;
    internal string SourceAdminConnection => new SqlConnectionStringBuilder(_admin.ConnectionString) { InitialCatalog = Source, Pooling = false }.ConnectionString;
    internal string SourceReadConnection => ReadConnection(Source, SourceLogin);
    internal string TargetReadConnection => ReadConnection(Target, TargetLogin);

    private DataImportSqlFixture(string connection)
    {
        _admin = new SqlConnectionStringBuilder(connection) { InitialCatalog = "master", Pooling = false };
        Assert.StartsWith("127.0.0.1,", _admin.DataSource, StringComparison.Ordinal);
    }

    private string ReadConnection(string database, string login) => new SqlConnectionStringBuilder(_admin.ConnectionString)
    {
        InitialCatalog = database,
        UserID = login,
        Password = _password,
        IntegratedSecurity = false,
        Pooling = false
    }.ConnectionString;

    internal static async Task<DataImportSqlFixture> CreateAsync(CancellationToken ct)
    {
        string? configured = Environment.GetEnvironmentVariable("ORDERPRO_DATAIMPORT_TEST_SQLSERVER");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(configured), "Use disposable loopback SQL Server.");
        var fixture = new DataImportSqlFixture(configured);
        try
        {
            await using var master = new SqlConnection(fixture._admin.ConnectionString);
            await master.OpenAsync(ct);
            await master.ExecuteAsync($"CREATE DATABASE [{fixture.Target}];");
            await master.ExecuteAsync($"CREATE DATABASE [{fixture.Source}];");
            await master.ExecuteAsync($"CREATE LOGIN [{fixture.SourceLogin}] WITH PASSWORD=N'{fixture._password}', CHECK_POLICY=OFF;");
            await master.ExecuteAsync($"CREATE LOGIN [{fixture.TargetLogin}] WITH PASSWORD=N'{fixture._password}', CHECK_POLICY=OFF;");
            await using var source = new SqlConnection(fixture.SourceAdminConnection);
            await source.OpenAsync(ct);
            await source.ExecuteAsync($"CREATE USER [{fixture.SourceLogin}] FOR LOGIN [{fixture.SourceLogin}]; GRANT SELECT ON SCHEMA::dbo TO [{fixture.SourceLogin}];");
            await source.ExecuteAsync("CREATE TABLE dbo.PublicationBatches (ID bigint IDENTITY PRIMARY KEY, TableName nvarchar(100) NOT NULL, GUID uniqueidentifier NOT NULL, StartDate datetime2 NOT NULL, Status int NOT NULL);");
            return fixture;
        }
        catch
        {
            await fixture.DisposeAsync();
            throw;
        }
    }

    internal ServiceProvider CreateProvider(bool destinations = false, int extractBatchSize = 1, bool sourcePooling = false, bool targetPooling = false)
    {
        var configuration = new ConfigurationManager
        {
            ["ConnectionStrings:WriteDatabase"] = new SqlConnectionStringBuilder(TargetConnection) { Pooling = targetPooling }.ConnectionString,
            ["ConnectionStrings:ReadDatabase"] = TargetReadConnection,
            ["DataImport:Source:ConnectionString"] = new SqlConnectionStringBuilder(SourceReadConnection) { Pooling = sourcePooling }.ConnectionString,
            ["DataImport:Extract:BatchSize"] = extractBatchSize.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["DataImport:Apply:BatchSize"] = "100",
            ["DataImport:Apply:RetryDelaySeconds"] = "1"
        };

        _configurations.Add(configuration);
        Assembly[] assemblies = destinations
            ? [System.Reflection.Assembly.Load("OrderPro.Modules.DataImport.Application"), CatalogModule.ApplicationAssembly, CustomersModule.ApplicationAssembly, PricingModule.ApplicationAssembly]
            : [System.Reflection.Assembly.Load("OrderPro.Modules.DataImport.Application")];
        IServiceCollection services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<IDateTimeProvider>(new Clock())
            .AddApplication(assemblies)
            .AddDataImportModule(configuration);
        if (destinations)
        {
            services.AddCatalogModule(configuration);
            services.AddCustomersModule(configuration);
            services.AddPricingModule(configuration);
        }
        return services.BuildServiceProvider();
    }

    internal async Task GrantTargetReaderAsync(CancellationToken ct)
    {
        await using var connection = new SqlConnection(TargetConnection);
        await connection.OpenAsync(ct);
        await connection.ExecuteAsync($"CREATE USER [{TargetLogin}] FOR LOGIN [{TargetLogin}]; GRANT SELECT ON SCHEMA::dataimport TO [{TargetLogin}];");
        foreach (string schema in new[] { "catalog", "customers", "pricing" })
        {
            await connection.ExecuteAsync($"IF SCHEMA_ID(N'{schema}') IS NOT NULL GRANT SELECT ON SCHEMA::[{schema}] TO [{TargetLogin}];");
        }
    }

    internal static async Task MigrateDataImportAsync(ServiceProvider provider, CancellationToken ct)
    {
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<DataImportDbContext>().Database.MigrateAsync(ct);
    }

    // DTO-driven fixtures create only the known external publication table columns, not a production copy.
    internal static async Task CreateTableAsync(SqlConnection sql, string table, Type rowType)
    {
        string columns = string.Join(", ", rowType.GetProperties().Select(p => $"[{p.Name}] {SqlType(Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType)} NULL"));
        await sql.ExecuteAsync($"CREATE TABLE dbo.[{table}] ({columns});");
    }

    internal static async Task InsertRowAsync(SqlConnection sql, string table, Type rowType, Guid id, Guid publication, Dictionary<string, object?>? overrides = null)
    {
        PropertyInfo[] properties = rowType.GetProperties();
        var values = new DynamicParameters();
        foreach (PropertyInfo p in properties)
        {
            object? value = p.Name switch
            {
                "Id" => id,
                "PublicationBatchesGUID" => publication,
                "DMLTypeID" => 1,
                "RowVersion" => new byte[] { 1, 2, 3 },
                _ => DefaultValue(p.PropertyType, id)
            };
            if (overrides?.TryGetValue(p.Name, out object? replacement) == true) { value = replacement; }
            values.Add(p.Name, value);
        }
        await sql.ExecuteAsync($"INSERT dbo.[{table}] ({string.Join(",", properties.Select(p => $"[{p.Name}]"))}) VALUES ({string.Join(",", properties.Select(p => $"@{p.Name}"))});", values);
    }

    internal static Task InsertPublicationAsync(SqlConnection sql, string table, Guid publication, int status = 0) =>
        sql.ExecuteAsync("INSERT dbo.PublicationBatches (TableName, GUID, StartDate, Status) VALUES (@table, @publication, SYSUTCDATETIME(), @status);", new { table, publication, status });

    private static string SqlType(Type type)
    {
        if (type == typeof(Guid)) { return "uniqueidentifier"; }
        if (type == typeof(string)) { return "nvarchar(500)"; }
        if (type == typeof(int)) { return "int"; }
        if (type == typeof(long)) { return "bigint"; }
        if (type == typeof(decimal)) { return "decimal(18,4)"; }
        if (type == typeof(bool)) { return "bit"; }
        if (type == typeof(DateTime)) { return "datetime2(7)"; }
        if (type == typeof(byte[])) { return "varbinary(8)"; }
        throw new InvalidOperationException(type.FullName);
    }

    private static object? DefaultValue(Type type, Guid id)
    {
        if (Nullable.GetUnderlyingType(type) is not null) { return null; }
        if (type == typeof(string)) { return string.Empty; }
        if (type == typeof(Guid)) { return id; }
        if (type == typeof(bool)) { return true; }
        if (type == typeof(int)) { return 1; }
        if (type == typeof(long)) { return 1L; }
        if (type == typeof(decimal)) { return 0m; }
        if (type == typeof(DateTime)) { return new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Utc); }
        if (type == typeof(byte[])) { return new byte[] { 1 }; }
        throw new InvalidOperationException(type.FullName);
    }

    public async ValueTask DisposeAsync()
    {
        foreach (ConfigurationManager configuration in _configurations) { configuration.Dispose(); }
        SqlConnection.ClearAllPools();
        await using var admin = new SqlConnection(_admin.ConnectionString);
        await admin.OpenAsync();
        foreach (string db in new[] { Target, Source })
        {
            await admin.ExecuteAsync($"IF DB_ID(N'{db}') IS NOT NULL BEGIN ALTER DATABASE [{db}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{db}]; END;");
        }
        foreach (string login in new[] { SourceLogin, TargetLogin })
        {
            await admin.ExecuteAsync($"IF SUSER_ID(N'{login}') IS NOT NULL DROP LOGIN [{login}];");
        }
    }

    private sealed class Clock : IDateTimeProvider
    {
        public DateTime UtcNow => DateTime.UtcNow;
        public DateTime Now => DateTime.Now;
    }
}
