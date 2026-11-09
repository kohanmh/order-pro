namespace OrderPro.Modules.DataImport.Infrastructure.Extract;

internal sealed class ExtractOptions
{
    public const string SectionName = "DataImport:Extract";

    public int IntervalInSeconds { get; init; }

    public int BatchSize { get; init; }
}
