namespace OrderPro.Modules.DataImport.Infrastructure.Apply;

internal sealed class ApplyOptions
{
    public const string SectionName = "DataImport:Apply";

    public bool Enabled { get; init; } = true;

    public int IntervalInSeconds { get; init; } = 15;

    public int BatchSize { get; init; } = 5000;

    public int MaxAttempts { get; init; } = 2;

    public int RetryDelaySeconds { get; init; } = 60;
}
