using System.Data;

namespace OrderPro.Modules.DataImport.Infrastructure.Extract.Readers;

internal interface IEtlTableReader
{
    string EntityType { get; }

    Task<IReadOnlyList<EtlExtractedRow>> ReadPageAsync(
        IDbConnection connection,
        Guid publicationBatchGuid,
        string? lastProcessedId,
        int batchSize,
        CancellationToken cancellationToken);
}
