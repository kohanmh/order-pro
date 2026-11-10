namespace OrderPro.Modules.Catalog.PublicApi;

public interface ICatalogApi
{
    Task<Guid> AddAsync();
}