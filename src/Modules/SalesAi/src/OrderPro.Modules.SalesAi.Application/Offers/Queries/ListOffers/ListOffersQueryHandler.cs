using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.SalesAi.Application.Abstractions.Catalog;
using OrderPro.Modules.SalesAi.Application.Abstractions.Customers;

namespace OrderPro.Modules.SalesAi.Application.Offers.Queries.ListOffers;

internal sealed class ListOffersQueryHandler(
    IListOffersQueryRepository repository,
    ICustomerDirectoryClient customers,
    ICatalogProductClient catalog,
    ICustomerDirectoryApi customerApi,
    ICatalogProductDirectoryApi catalogApi) : IQueryHandler<ListOffersQuery, PaginatedResult<ListedOffer>>
{
    public async Task<Result<PaginatedResult<ListedOffer>>> Handle(
        ListOffersQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        Guid[] matchedCustomerIds = [];
        Guid[] matchedStoreIds = [];
        Guid[] matchedProductIds = [];
        string[] matchedKinds = [];
        string[] matchedStatuses = [];
        if (search is not null)
        {
            Task<IReadOnlyList<Guid>> customersTask = customerApi.SearchCustomerIdsAsync(search, cancellationToken);
            Task<IReadOnlyList<Guid>> storesTask = customerApi.SearchStoreIdsAsync(search, cancellationToken);
            Task<IReadOnlyList<Guid>> productsTask = catalogApi.SearchProductIdsAsync(search, includeInactive: true, cancellationToken);
            await Task.WhenAll(customersTask, storesTask, productsTask);
            matchedCustomerIds = [.. (await customersTask).Where(id => id != Guid.Empty).Distinct()];
            matchedStoreIds = [.. (await storesTask).Where(id => id != Guid.Empty).Distinct()];
            matchedProductIds = [.. (await productsTask).Where(id => id != Guid.Empty).Distinct()];
            matchedKinds = OfferLabels.KindsMatching(search);
            matchedStatuses = OfferLabels.StatusesMatching(search);
        }

        bool hasCustomerMatch = matchedCustomerIds.Length > 0;
        bool hasStoreMatch = matchedStoreIds.Length > 0;
        bool hasProductMatch = matchedProductIds.Length > 0;
        bool hasKindMatch = matchedKinds.Length > 0;
        bool hasStatusMatch = matchedStatuses.Length > 0;

        (int totalCount, List<ListOffersRow> rows) = await repository.ReadAsync(request, page, pageSize, search, hasCustomerMatch, hasStoreMatch, hasProductMatch, hasKindMatch, hasStatusMatch, matchedCustomerIds, matchedStoreIds, matchedProductIds, matchedKinds, matchedStatuses, cancellationToken);

        Guid[] customerIds = [.. rows.Select(row => row.CustomerId).Where(id => id != Guid.Empty).Distinct()];
        Guid[] storeIds =
        [
            .. rows.Select(row => row.StoreId)
                .Where(id => id is Guid value && value != Guid.Empty)
                .Select(id => id!.Value)
                .Distinct()
        ];
        Guid[] productIds =
        [
            .. rows.Select(row => row.ProductId)
                .Where(id => id != Guid.Empty)
                .Distinct()
        ];

        Task<IReadOnlyDictionary<Guid, string>> customerNamesTask =
            customers.GetCustomerNamesAsync(customerIds, cancellationToken);
        Task<IReadOnlyDictionary<Guid, string>> storeNamesTask =
            customers.GetStoreNamesAsync(storeIds, cancellationToken);
        Task<IReadOnlyDictionary<Guid, string>> productNamesTask =
            catalog.GetProductNamesAsync(productIds, cancellationToken);

        await Task.WhenAll(customerNamesTask, storeNamesTask, productNamesTask);

        IReadOnlyDictionary<Guid, string> customerNames = await customerNamesTask;
        IReadOnlyDictionary<Guid, string> storeNames = await storeNamesTask;
        IReadOnlyDictionary<Guid, string> productNames = await productNamesTask;

        List<ListedOffer> items =
        [
            .. rows.Select(row => new ListedOffer(
                row.Id,
                Named(row.CustomerId, customerNames),
                NamedOrNull(row.StoreId, storeNames),
                NamedOrNull(row.ProductId, productNames),
                OfferLabels.KindToPersian(row.OfferKind),
                OfferLabels.StatusToPersian(row.Status),
                row.SuggestedQuantity,
                row.Amount,
                row.DiscountPercent,
                row.ExpiresAtUtc,
                row.CreatedAtUtc))
        ];

        return new PaginatedResult<ListedOffer>(items, page, pageSize, totalCount);
    }

    private static OfferNamedRef Named(Guid id, IReadOnlyDictionary<Guid, string> names) =>
        new(id, names.TryGetValue(id, out string? name) ? name : string.Empty);

    private static OfferNamedRef? NamedOrNull(Guid? id, IReadOnlyDictionary<Guid, string> names) =>
        id is Guid value && value != Guid.Empty ? Named(value, names) : null;


}
