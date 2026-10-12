namespace OrderPro.Modules.Engagement.Infrastructure.Ordering;

internal sealed class OrderingClientOptions
{
    public const string SectionName = "Engagement:Ordering";

    public string BaseUrl { get; init; } = string.Empty;
}
