namespace OrderPro.Modules.Engagement.Infrastructure.Customers;

public sealed class CustomersClientOptions
{
    public const string SectionName = "Engagement:Customers";

    public string BaseUrl { get; init; } = string.Empty;
}
