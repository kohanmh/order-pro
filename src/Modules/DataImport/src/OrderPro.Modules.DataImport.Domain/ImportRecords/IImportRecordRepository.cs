namespace OrderPro.Modules.DataImport.Domain.ImportRecords;

public interface IImportRecordRepository
{
    Task<ImportRecord?> GetAsync(long id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ImportRecord>> GetReadyToApplyAsync(
        string entityType,
        int take,
        DateTime now,
        CancellationToken cancellationToken = default);

    Task<bool> HasOpenRecordsAsync(Guid batchId, CancellationToken cancellationToken = default);
}
