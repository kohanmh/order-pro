using System.Data.Common;

namespace OrderPro.Modules.DataImport.Application.Abstractions.Data;

public interface IEtlSourceConnectionFactory
{
    ValueTask<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default);
}
