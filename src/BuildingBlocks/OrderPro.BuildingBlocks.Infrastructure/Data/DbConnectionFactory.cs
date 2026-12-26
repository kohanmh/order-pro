using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.BuildingBlocks.Infrastructure.Data;

public sealed class DbConnectionFactory(string connectionString) : IDbConnectionFactory
{
    public static (string Read, string Write) GetRequiredIsolatedConnectionStrings(IConfiguration configuration)
    {
        string read = GetRequiredConnectionString(configuration, "ReadDatabase");
        string write = GetRequiredConnectionString(configuration, "WriteDatabase");
        var readSettings = new SqlConnectionStringBuilder(read);
        var writeSettings = new SqlConnectionStringBuilder(write);

        if (string.IsNullOrWhiteSpace(readSettings.InitialCatalog) || !HasSqlLogin(readSettings))
        {
            throw new InvalidOperationException("ConnectionStrings:ReadDatabase requires an explicit database and a dedicated SQL login.");
        }

        bool integratedWrite = writeSettings.IntegratedSecurity
            && writeSettings.Authentication == SqlAuthenticationMethod.NotSpecified
            && string.IsNullOrWhiteSpace(writeSettings.UserID) && string.IsNullOrEmpty(writeSettings.Password);
        if (string.IsNullOrWhiteSpace(writeSettings.InitialCatalog) || writeSettings.ApplicationIntent == ApplicationIntent.ReadOnly
            || (!integratedWrite && !HasSqlLogin(writeSettings)))
        {
            throw new InvalidOperationException("ConnectionStrings:WriteDatabase requires an explicit writable database and SQL login or Windows authentication.");
        }

        if (!integratedWrite && string.Equals(readSettings.UserID, writeSettings.UserID, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("ReadDatabase and WriteDatabase must use different logins.");
        }

        // A listener or replica may use a different endpoint for the same catalog.
        if (!string.Equals(readSettings.InitialCatalog, writeSettings.InitialCatalog, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("ReadDatabase and WriteDatabase must use the same database catalog name.");
        }

        return (read, write);

        static bool HasSqlLogin(SqlConnectionStringBuilder settings) =>
            !settings.IntegratedSecurity
            && settings.Authentication is SqlAuthenticationMethod.NotSpecified or SqlAuthenticationMethod.SqlPassword
            && !string.IsNullOrWhiteSpace(settings.UserID) && !string.IsNullOrEmpty(settings.Password);
    }

    public static string GetRequiredConnectionString(IConfiguration configuration, string name)
    {
        string? value = configuration.GetConnectionString(name);
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException($"ConnectionStrings:{name} is required.");
        }

        try
        {
            if (!string.IsNullOrWhiteSpace(new SqlConnectionStringBuilder(value).DataSource))
            {
                return value;
            }
        }
        catch (ArgumentException)
        {
            // The provider exception can include configuration input.
        }

        throw new InvalidOperationException($"ConnectionStrings:{name} must be a valid SQL Server connection string with a data source.");
    }

    public static async Task EnsurePrimaryAsync(DbConnection connection, CancellationToken cancellationToken)
    {
        await using DbCommand command = connection.CreateCommand();
        command.CommandText = "SELECT CONVERT(nvarchar(60), DATABASEPROPERTYEX(DB_NAME(), 'Updateability'));";
        command.CommandTimeout = 10;
        if (await command.ExecuteScalarAsync(cancellationToken) is not "READ_WRITE")
        {
            throw new InvalidOperationException("This operation requires ReadDatabase to connect to the primary database using a read-only principal.");
        }
    }

    public ValueTask<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default) =>
        OpenAsync(connectionString, cancellationToken);

    internal ValueTask<DbConnection> OpenPrimaryReadConnectionAsync(CancellationToken cancellationToken)
    {
        var settings = new SqlConnectionStringBuilder(connectionString);
        if (settings.ApplicationIntent == ApplicationIntent.ReadOnly)
        {
            // ReadWrite is the listener routing intent. The original read-only login still controls permissions.
            settings.ApplicationIntent = ApplicationIntent.ReadWrite;
            return OpenAsync(settings.ConnectionString, cancellationToken);
        }

        return OpenConnectionAsync(cancellationToken);
    }

    private static async ValueTask<DbConnection> OpenAsync(string connectionString, CancellationToken cancellationToken)
    {
        var connection = new SqlConnection(connectionString);

        try
        {
            await connection.OpenAsync(cancellationToken);
            return connection;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }
}
