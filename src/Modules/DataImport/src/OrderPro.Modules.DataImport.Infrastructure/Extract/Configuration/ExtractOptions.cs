namespace OrderPro.Modules.DataImport.Infrastructure.Extract.Configuration;

internal sealed class ExtractOptions
{
    public const string SectionName = "DataImport:Extract";

    public int IntervalInSeconds { get; init; } = 86400;

    public int BatchSize { get; init; } = 5000;
}
