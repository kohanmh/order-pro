using OrderPro.Modules.DataImport.Domain.ImportRecords;

namespace OrderPro.Modules.DataImport.Infrastructure.Apply;

internal interface IImportEntityApplicator
{
    string EntityType { get; }

    Task<IReadOnlyDictionary<long, ApplyOutcome>> ApplyManyAsync(
        IReadOnlyList<ImportRecord> records,
        CancellationToken cancellationToken);
}

internal sealed record ApplyOutcome(bool Succeeded, string? Error = null)
{
    public static ApplyOutcome Ok() => new(true);
    public static ApplyOutcome Fail(string error) => new(false, error);
}
