using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.SalesAi.Application.Abstractions.Catalog;
using OrderPro.Modules.SalesAi.Application.Abstractions.Customers;

namespace OrderPro.Modules.SalesAi.Application.Offers.Queries.ListOffers;

internal sealed class ListOffersQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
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

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string fromSql =
            """
            FROM [salesai].Offers AS o
            WHERE (@CustomerId IS NULL OR o.CustomerId = @CustomerId)
              AND (@StoreId IS NULL OR o.StoreId = @StoreId)
              AND (@UserId IS NULL OR o.UserId IS NULL OR o.UserId = @UserId)
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), o.Id) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), o.CustomerId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), o.StoreId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), o.ProductId) LIKE N'%' + @Search + N'%'
                    OR LOWER(o.OfferKind) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(o.Status) LIKE N'%' + LOWER(@Search) + N'%'
                    OR (@HasCustomerMatch = 1 AND o.CustomerId IN @CustomerIds)
                    OR (@HasStoreMatch = 1 AND o.StoreId IN @StoreIds)
                    OR (@HasProductMatch = 1 AND o.ProductId IN @ProductIds)
                    OR (@HasKindMatch = 1 AND o.OfferKind IN @Kinds)
                    OR (@HasStatusMatch = 1 AND o.Status IN @Statuses)
                  )
            """;
        var parameters = new
        {
            request.CustomerId,
            request.StoreId,
            request.UserId,
            Search = search,
            HasCustomerMatch = hasCustomerMatch ? 1 : 0,
            HasStoreMatch = hasStoreMatch ? 1 : 0,
            HasProductMatch = hasProductMatch ? 1 : 0,
            HasKindMatch = hasKindMatch ? 1 : 0,
            HasStatusMatch = hasStatusMatch ? 1 : 0,
            CustomerIds = hasCustomerMatch ? matchedCustomerIds : [Guid.Empty],
            StoreIds = hasStoreMatch ? matchedStoreIds : [Guid.Empty],
            ProductIds = hasProductMatch ? matchedProductIds : [Guid.Empty],
            Kinds = hasKindMatch ? matchedKinds : [string.Empty],
            Statuses = hasStatusMatch ? matchedStatuses : [string.Empty],
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        int totalCount = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition($"SELECT COUNT(*) {fromSql};", parameters, cancellationToken: cancellationToken));

        const string dataSql =
            $"""
            SELECT
                o.Id,
                o.CustomerId,
                o.StoreId,
                o.ProductId,
                o.OfferKind,
                o.Status,
                o.SuggestedQuantity,
                o.Amount,
                o.DiscountPercent,
                o.ExpiresAtUtc,
                o.CreatedAtUtc
            {fromSql}
            ORDER BY o.CreatedAtUtc DESC, o.Id DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<OfferRow> rows = (await connection.QueryAsync<OfferRow>(
            new CommandDefinition(
                dataSql,
                parameters,
                cancellationToken: cancellationToken))).AsList();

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

    private sealed record OfferRow(
        Guid Id,
        Guid CustomerId,
        Guid? StoreId,
        Guid ProductId,
        string OfferKind,
        string Status,
        int SuggestedQuantity,
        decimal Amount,
        decimal DiscountPercent,
        DateTime? ExpiresAtUtc,
        DateTime CreatedAtUtc);
}
