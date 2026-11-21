namespace OrderPro.Modules.Pricing.Infrastructure.Http;

public sealed class CustomersClientOptions
{
    public const string SectionName = "Pricing:Customers";

    public string BaseUrl { get; init; } = string.Empty;
}
