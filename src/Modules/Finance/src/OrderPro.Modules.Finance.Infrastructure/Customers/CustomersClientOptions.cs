namespace OrderPro.Modules.Finance.Infrastructure.Customers;

public sealed class CustomersClientOptions
{
    public const string SectionName = "Finance:Customers";

    public string BaseUrl { get; init; } = string.Empty;
}
