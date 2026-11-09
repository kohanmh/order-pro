using System.Data;

namespace OrderPro.Modules.DataImport.Infrastructure.Extract.Readers;

internal interface IEtlTableReader
{
    string EntityType { get; }

    Task<EtlTableExtractResult> ReadAsync(
        IDbConnection connection,
        int batchSize,
        CancellationToken cancellationToken);
}
