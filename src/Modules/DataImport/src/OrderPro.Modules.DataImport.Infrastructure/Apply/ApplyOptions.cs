namespace OrderPro.Modules.DataImport.Infrastructure.Apply;

internal sealed class ApplyOptions
{
    public const string SectionName = "DataImport:Apply";

    public int IntervalInSeconds { get; init; } = 15;

    public int BatchSize { get; init; } = 500;

    public int MaxAttempts { get; init; } = 5;

    public int RetryDelaySeconds { get; init; } = 60;
}
