namespace OrderPro.Modules.DataImport.Infrastructure.Extract;

internal sealed class SourceOptions
{
    public const string SectionName = "DataImport:Source";

    public string ConnectionString { get; init; } = string.Empty;
}
