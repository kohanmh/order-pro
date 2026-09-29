namespace OrderPro.Modules.Engagement.Application.Abstractions.Security;

public sealed class EngagementInternalOptions
{
    public const string SectionName = "Engagement";

    public string InternalApiKey { get; init; } = string.Empty;
}
