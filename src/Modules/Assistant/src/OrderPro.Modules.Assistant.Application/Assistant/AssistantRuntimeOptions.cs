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
}
