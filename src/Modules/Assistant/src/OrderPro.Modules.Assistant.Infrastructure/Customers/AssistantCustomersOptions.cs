namespace OrderPro.Modules.Assistant.Infrastructure.Customers;

public sealed class AssistantCustomersOptions
{
    public const string SectionName = "Assistant:Customers";

    public string BaseUrl { get; init; } = string.Empty;
}
