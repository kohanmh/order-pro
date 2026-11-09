using System.Data.Common;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OrderPro.Modules.DataImport.Application.Abstractions.Data;
using OrderPro.Modules.DataImport.Infrastructure.Extract.Readers;
using Quartz;

namespace OrderPro.Modules.DataImport.Infrastructure.Extract;

[DisallowConcurrentExecution]
internal sealed class ExtractEtlJob(
    IEtlSourceConnectionFactory etlSourceConnectionFactory,
    IEnumerable<IEtlTableReader> tableReaders,
    IOptions<ExtractOptions> extractOptions,
    ILogger<ExtractEtlJob> logger) : IJob
{
    public async Task Execute(IJobExecutionContext context)
    {
        logger.LogInformation("DataImport - Beginning ETL extract");

        await using DbConnection connection =
            await etlSourceConnectionFactory.OpenConnectionAsync(context.CancellationToken);

        int batchSize = extractOptions.Value.BatchSize;

        foreach (IEtlTableReader reader in tableReaders)
        {
            EtlTableExtractResult result = await reader.ReadAsync(
                connection,
                batchSize,
                context.CancellationToken);

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation(
                    "DataImport - Extracted {RowCount} rows for {EntityType} (batchSize={BatchSize})",
                    result.RowCount,
                    result.EntityType,
                    batchSize);
            }
        }

        logger.LogInformation("DataImport - Completed ETL extract");
    }
}
