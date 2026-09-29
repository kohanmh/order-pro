namespace OrderPro.Modules.Assistant.Infrastructure.Ordering;

public sealed class AssistantOrderingOptions
{
    public const string SectionName = "Assistant:Ordering";

    public string BaseUrl { get; init; } = string.Empty;
}
