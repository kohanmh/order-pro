using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;
using OrderPro.Modules.DataImport.Application.Abstractions.Data;

namespace OrderPro.Modules.DataImport.Infrastructure.Extract;

internal sealed class EtlSourceConnectionFactory(IOptions<SourceOptions> sourceOptions) : IEtlSourceConnectionFactory
{
    public async ValueTask<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
    {
        string connectionString = sourceOptions.Value.ConnectionString;

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"{SourceOptions.SectionName}:ConnectionString is not configured.");
        }

        var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        return connection;
    }
}
