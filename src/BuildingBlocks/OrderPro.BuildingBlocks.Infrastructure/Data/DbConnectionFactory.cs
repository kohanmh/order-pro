using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.BuildingBlocks.Infrastructure.Data;

public sealed class DbConnectionFactory(string connectionString) : IDbConnectionFactory
{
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

    public async ValueTask<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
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
