namespace OrderPro.Modules.Engagement.Infrastructure.Pricing;

public sealed class PricingClientOptions
{
    public const string SectionName = "Engagement:Pricing";

    public string BaseUrl { get; init; } = string.Empty;
}
