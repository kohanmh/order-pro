namespace OrderPro.Modules.DataImport.Infrastructure.Extract.Configuration;

internal sealed class SourceOptions
{
    public const string SectionName = "DataImport:Source";

    public string ConnectionString { get; init; } = string.Empty;
}
