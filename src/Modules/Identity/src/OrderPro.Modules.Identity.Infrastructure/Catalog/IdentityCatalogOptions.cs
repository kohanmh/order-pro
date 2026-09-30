namespace OrderPro.Modules.Identity.Infrastructure.Catalog;

public sealed class IdentityCatalogOptions
{
    public const string SectionName = "Identity:Catalog";

    public string BaseUrl { get; init; } = string.Empty;
}
