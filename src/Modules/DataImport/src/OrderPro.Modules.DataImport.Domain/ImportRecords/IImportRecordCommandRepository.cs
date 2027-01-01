using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.DataImport.Domain.ImportRecords;

public interface IImportRecordCommandRepository : IGenericCommandRepository<ImportRecord, long>
{
    Task<IReadOnlyList<ImportRecord>> GetReadyToApplyAsync(string entityType, int take, DateTime now, CancellationToken cancellationToken = default);
    Task<bool> HasOpenRecordsAsync(Guid batchId, CancellationToken cancellationToken = default);
}
