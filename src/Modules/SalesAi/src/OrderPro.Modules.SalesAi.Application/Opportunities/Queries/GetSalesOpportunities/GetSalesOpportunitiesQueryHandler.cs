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
using OrderPro.Modules.SalesAi.Application.Opportunities.Queries.GetSalesOpportunity;

namespace OrderPro.Modules.SalesAi.Application.Opportunities.Queries.GetSalesOpportunities;

internal sealed class GetSalesOpportunitiesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICustomerDirectoryClient customers,
    ICatalogProductClient catalog,
    ICustomerDirectoryApi customerApi,
    ICatalogProductDirectoryApi catalogApi)
    : IQueryHandler<GetSalesOpportunitiesQuery, PaginatedResult<SalesOpportunityItemResponse>>
{
    public async Task<Result<PaginatedResult<SalesOpportunityItemResponse>>> Handle(
        GetSalesOpportunitiesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        Guid[] matchedCustomerIds = [];
        Guid[] matchedStoreIds = [];
        Guid[] matchedProductIds = [];
        string[] matchedTypes = [];
        if (search is not null)
        {
            Task<IReadOnlyList<Guid>> customersTask = customerApi.SearchCustomerIdsAsync(search, cancellationToken);
            Task<IReadOnlyList<Guid>> storesTask = customerApi.SearchStoreIdsAsync(search, cancellationToken);
            Task<IReadOnlyList<Guid>> productsTask = catalogApi.SearchProductIdsAsync(search, includeInactive: true, cancellationToken);
            await Task.WhenAll(customersTask, storesTask, productsTask);
            matchedCustomerIds = [.. (await customersTask).Where(id => id != Guid.Empty).Distinct()];
            matchedStoreIds = [.. (await storesTask).Where(id => id != Guid.Empty).Distinct()];
            matchedProductIds = [.. (await productsTask).Where(id => id != Guid.Empty).Distinct()];
            matchedTypes = OpportunityTypeLabels.TypesMatching(search);
        }

        bool hasCustomerMatch = matchedCustomerIds.Length > 0;
        bool hasStoreMatch = matchedStoreIds.Length > 0;
        bool hasProductMatch = matchedProductIds.Length > 0;
        bool hasTypeMatch = matchedTypes.Length > 0;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string fromSql =
            """
            FROM [salesai].Opportunities AS o
            WHERE (
                @Search IS NULL
                OR CONVERT(nvarchar(36), o.Id) LIKE N'%' + @Search + N'%'
                OR LOWER(o.Title) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(o.OpportunityType) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(o.Status) LIKE '%' + LOWER(@Search) + '%'
                OR CONVERT(nvarchar(36), o.CustomerId) LIKE N'%' + @Search + N'%'
                OR CONVERT(nvarchar(36), o.StoreId) LIKE N'%' + @Search + N'%'
                OR CONVERT(nvarchar(36), o.ProductId) LIKE N'%' + @Search + N'%'
                OR (@HasCustomerMatch = 1 AND o.CustomerId IN @CustomerIds)
                OR (@HasStoreMatch = 1 AND o.StoreId IN @StoreIds)
                OR (@HasProductMatch = 1 AND o.ProductId IN @ProductIds)
                OR (@HasTypeMatch = 1 AND o.OpportunityType IN @Types)
            )
            """;

        var filter = new
        {
            Search = search,
            HasCustomerMatch = hasCustomerMatch ? 1 : 0,
            HasStoreMatch = hasStoreMatch ? 1 : 0,
            HasProductMatch = hasProductMatch ? 1 : 0,
            HasTypeMatch = hasTypeMatch ? 1 : 0,
            CustomerIds = hasCustomerMatch ? matchedCustomerIds : [Guid.Empty],
            StoreIds = hasStoreMatch ? matchedStoreIds : [Guid.Empty],
            ProductIds = hasProductMatch ? matchedProductIds : [Guid.Empty],
            Types = hasTypeMatch ? matchedTypes : [string.Empty]
        };
        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(*) {fromSql};", filter, cancellationToken: cancellationToken));

        const string dataSql =
            $"""
            SELECT
                o.Id,
                o.CustomerId,
                o.StoreId,
                o.ProductId,
                o.Title,
                o.OpportunityType,
                o.Score,
                o.Status,
                o.DetectedAtUtc
            {fromSql}
            ORDER BY o.DetectedAtUtc DESC, o.Id
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<OpportunityRow> rows = (await connection.QueryAsync<OpportunityRow>(new CommandDefinition(
            dataSql,
            new
            {
                filter.Search,
                filter.HasCustomerMatch,
                filter.HasStoreMatch,
                filter.HasProductMatch,
                filter.HasTypeMatch,
                filter.CustomerIds,
                filter.StoreIds,
                filter.ProductIds,
                filter.Types,
                Offset = (page - 1) * pageSize,
                PageSize = pageSize
            },
            cancellationToken: cancellationToken))).AsList();

        Guid[] customerIds = [.. rows.Select(row => row.CustomerId).Where(id => id != Guid.Empty).Distinct()];
        Guid[] storeIds = [.. rows.Select(row => row.StoreId).Where(id => id is Guid value && value != Guid.Empty).Select(id => id!.Value).Distinct()];
        Guid[] productIds = [.. rows.Select(row => row.ProductId).Where(id => id is Guid value && value != Guid.Empty).Select(id => id!.Value).Distinct()];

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

        List<SalesOpportunityItemResponse> items =
        [
            .. rows.Select(row => new SalesOpportunityItemResponse(
                row.Id,
                Named(row.CustomerId, customerNames),
                NamedOrNull(row.StoreId, storeNames),
                NamedOrNull(row.ProductId, productNames),
                row.Title,
                OpportunityTypeLabels.ToPersian(row.OpportunityType),
                row.Score,
                row.Status,
                row.DetectedAtUtc))
        ];

        return new PaginatedResult<SalesOpportunityItemResponse>(items, page, pageSize, totalCount);
    }

    private static SalesOpportunityNamedRef Named(Guid id, IReadOnlyDictionary<Guid, string> names) =>
        new(id, names.TryGetValue(id, out string? name) ? name : string.Empty);

    private static SalesOpportunityNamedRef? NamedOrNull(Guid? id, IReadOnlyDictionary<Guid, string> names) =>
        id is Guid value && value != Guid.Empty ? Named(value, names) : null;

    private sealed record OpportunityRow(
        Guid Id,
        Guid CustomerId,
        Guid? StoreId,
        Guid? ProductId,
        string Title,
        string OpportunityType,
        decimal Score,
        string Status,
        DateTime DetectedAtUtc);
}
