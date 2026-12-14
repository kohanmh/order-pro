namespace OrderPro.Modules.Assistant.Application.Assistant;

public sealed class AssistantRuntimeOptions
{
    public int LeaseSeconds { get; init; } = 90;
    public int MaxRounds { get; init; } = 6;
    public int MaxToolCalls { get; init; } = 12;
    public int MaxHistoryMessages { get; init; } = 24;
    public int MemoryContextLimit { get; init; } = 12;
    public int TimeoutSeconds { get; init; } = 45;
    public int TurnDeadlineSeconds { get; init; } = 60;

    /// <summary>Catalog candidate pages fetched per search group before purchasability filter.</summary>
    public int SuggestionSearchPages { get; init; } = 3;

    /// <summary>Page size when expanding catalog candidates beyond the first search hit set.</summary>
    public int SuggestionSearchPageSize { get; init; } = 24;

    /// <summary>Max purchasable items returned per independent request group.</summary>
    public int SuggestionPerGroupLimit { get; init; } = 4;

    /// <summary>Minimum distinct related-store order occasions before claiming related-store popularity.</summary>
    public int RelatedStoreMinSample { get; init; } = 3;

    public AssistantSuggestionRankWeights SuggestionRankWeights { get; init; } =
        AssistantSuggestionRankWeights.Default;
}
