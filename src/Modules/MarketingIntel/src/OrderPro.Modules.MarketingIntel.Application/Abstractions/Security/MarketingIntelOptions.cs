namespace OrderPro.Modules.MarketingIntel.Application.Abstractions.Security;

public sealed class MarketingIntelOptions
{
    public const string SectionName = "MarketingIntel";

    public string InternalApiKey { get; init; } = string.Empty;
}
