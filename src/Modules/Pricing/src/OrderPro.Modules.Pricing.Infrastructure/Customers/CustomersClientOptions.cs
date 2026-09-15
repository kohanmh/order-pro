namespace OrderPro.Modules.Pricing.Infrastructure.Customers;

public sealed class CustomersClientOptions
{
    public const string SectionName = "Pricing:Customers";

    public string BaseUrl { get; init; } = string.Empty;
}
