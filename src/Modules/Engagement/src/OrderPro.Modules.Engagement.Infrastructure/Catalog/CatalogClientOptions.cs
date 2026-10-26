namespace OrderPro.Modules.Engagement.Infrastructure.Catalog;

public sealed class CatalogClientOptions
{
    public const string SectionName = "Engagement:Catalog";

    public string BaseUrl { get; init; } = string.Empty;
}
