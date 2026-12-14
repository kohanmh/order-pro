namespace OrderPro.Modules.Assistant.Infrastructure.Llm;

internal sealed class AssistantLlmOptions
{
    public const string SectionName = "Assistant:Llm";

    public string? BaseUrl { get; init; }
    public string? Model { get; init; }
    public string AuthMode { get; init; } = "bearer";
    public string? ApiKey { get; init; }
    public double Temperature { get; init; } = 0.3;
    public int MaxOutputTokens { get; init; } = 1024;
    public int TimeoutSeconds { get; init; } = 45;
    public int MaxRounds { get; init; } = 6;
    public int MaxToolCalls { get; init; } = 12;
    public int MaxHistoryMessages { get; init; } = 24;
    public int LeaseSeconds { get; init; } = 90;
    public int MemoryContextLimit { get; init; } = 12;
    public int TurnDeadlineSeconds { get; init; } = 60;
    public int MaxAttempts { get; init; } = 3;
    public int RetryBaseDelayMilliseconds { get; init; } = 100;
    public int SuggestionSearchPages { get; init; } = 3;
    public int SuggestionSearchPageSize { get; init; } = 24;
    public int SuggestionPerGroupLimit { get; init; } = 4;
    public int RelatedStoreMinSample { get; init; } = 3;

    public double RankWeightRelevance { get; init; } = 0.30;
    public double RankWeightStoreHistory { get; init; } = 0.25;
    public double RankWeightNeighbourhood { get; init; } = 0.15;
    public double RankWeightRealDiscount { get; init; } = 0.15;
    public double RankWeightRepurchase { get; init; } = 0.10;
    public double RankWeightGlobalPopularity { get; init; } = 0.05;
}
