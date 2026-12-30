namespace OrderPro.Modules.Catalog.PublicApi;

/// <summary>Read-only composition for consumers that need multiple Catalog query capabilities.</summary>
public interface ICatalogQueryApi : ICatalogProductDirectoryApi, ICatalogProductAccessApi, ICatalogPromotionApi
{
}
