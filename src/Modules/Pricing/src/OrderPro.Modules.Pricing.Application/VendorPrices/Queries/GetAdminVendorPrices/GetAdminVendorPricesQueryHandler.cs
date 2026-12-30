using OrderPro.Modules.Pricing.Application.VendorPrices.Queries;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;

namespace OrderPro.Modules.Pricing.Application.VendorPrices.Queries.GetAdminVendorPrices;

internal sealed class GetAdminVendorPricesQueryHandler(
    IVendorPriceQueryRepository repository,
    ICustomerDirectoryApi customerApi,
    ICatalogProductDirectoryApi catalogApi)
    : IQueryHandler<GetAdminVendorPricesQuery, PaginatedResult<VendorPriceAdminResponse>>
{


    public async Task<Result<PaginatedResult<VendorPriceAdminResponse>>> Handle(
        GetAdminVendorPricesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string searchTerm) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);
        string? search = searchTerm.Length == 0 ? null : searchTerm;

        Guid[] matchedProductIds = [];
        Guid[] matchedCustomerIds = [];
        Guid[] matchedStoreIds = [];
        if (search is not null)
        {
            Task<IReadOnlyList<Guid>> searchProductsTask = catalogApi.SearchProductIdsAsync(search, includeInactive: true, cancellationToken);
            Task<IReadOnlyList<Guid>> searchCustomersTask = customerApi.SearchCustomerIdsAsync(search, cancellationToken);
            Task<IReadOnlyList<Guid>> searchStoresTask = customerApi.SearchStoreIdsAsync(search, cancellationToken);
            await Task.WhenAll(searchProductsTask, searchCustomersTask, searchStoresTask);
            matchedProductIds = [.. (await searchProductsTask).Where(id => id != Guid.Empty).Distinct()];
            matchedCustomerIds = [.. (await searchCustomersTask).Where(id => id != Guid.Empty).Distinct()];
            matchedStoreIds = [.. (await searchStoresTask).Where(id => id != Guid.Empty).Distinct()];
        }

        (int totalCount, IReadOnlyList<PriceRow> rows) = await repository.GetAdminVendorPricesAsync(request, search, matchedProductIds, matchedCustomerIds, matchedStoreIds, page, pageSize, cancellationToken);

        Guid[] customerIds =
        [
            .. rows
                .Select(row => row.CustomerId)
                .Where(id => id is Guid value && value != Guid.Empty)
                .Select(id => id!.Value)
                .Distinct()
        ];
        Guid[] storeIds =
        [
            .. rows
                .Select(row => row.StoreId)
                .Where(id => id is Guid value && value != Guid.Empty)
                .Select(id => id!.Value)
                .Distinct()
        ];
        Guid[] productIds =
        [
            .. rows
                .Select(row => row.ProductId)
                .Where(id => id != Guid.Empty)
                .Distinct()
        ];

        Task<IReadOnlyDictionary<Guid, string>> customersTask =
            customerApi.GetCustomerNamesAsync(customerIds, cancellationToken);
        Task<IReadOnlyDictionary<Guid, string>> storesTask =
            customerApi.GetStoreNamesAsync(storeIds, cancellationToken);
        Task<IReadOnlyList<CatalogProductLookupItem>> productsTask =
            catalogApi.LookupProductsAsync(productIds, cancellationToken);
        await Task.WhenAll(customersTask, storesTask, productsTask);

        Dictionary<Guid, string> customers = new(await customersTask);
        Dictionary<Guid, string> stores = new(await storesTask);
        Dictionary<Guid, string> products = ToNameMap(await productsTask);

        return new PaginatedResult<VendorPriceAdminResponse>(
            [.. VendorPriceAdminMapping.ToResponses(rows, customers, stores, products)],
            page,
            pageSize,
            totalCount);
    }


    private static Dictionary<Guid, string> ToNameMap(IReadOnlyList<CatalogProductLookupItem> items) =>
        items
            .Where(item => item.Id != Guid.Empty)
            .GroupBy(item => item.Id)
            .ToDictionary(group => group.Key, group => group.First().Name);
}
