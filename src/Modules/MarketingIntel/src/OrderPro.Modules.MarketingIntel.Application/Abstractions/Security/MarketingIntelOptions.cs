namespace OrderPro.Modules.MarketingIntel.Application.Abstractions.Security;

public sealed class MarketingIntelOptions
{
    public const string SectionName = "MarketingIntel";

    public string InternalApiKey { get; init; } = string.Empty;

    public OrderingOptions Ordering { get; init; } = new();

    public InventoryOptions Inventory { get; init; } = new();

    public sealed class OrderingOptions
    {
        public string BaseUrl { get; init; } = string.Empty;
    }

    public sealed class InventoryOptions
    {
        public string BaseUrl { get; init; } = string.Empty;
    }
}
