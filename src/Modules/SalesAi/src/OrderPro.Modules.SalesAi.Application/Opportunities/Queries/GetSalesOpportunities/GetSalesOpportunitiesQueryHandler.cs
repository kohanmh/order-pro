using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Application.Abstractions.Catalog;
using OrderPro.Modules.SalesAi.Application.Abstractions.Customers;
using OrderPro.Modules.SalesAi.Application.Opportunities;
using OrderPro.Modules.SalesAi.Application.Opportunities.Queries.GetSalesOpportunity;

namespace OrderPro.Modules.SalesAi.Application.Opportunities.Queries.GetSalesOpportunities;

internal sealed class GetSalesOpportunitiesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICustomerDirectoryClient customers,
    ICatalogProductClient catalog)
    : IQueryHandler<GetSalesOpportunitiesQuery, PaginatedResult<SalesOpportunityItemResponse>>
{
    public async Task<Result<PaginatedResult<SalesOpportunityItemResponse>>> Handle(
        GetSalesOpportunitiesQuery request,
        CancellationToken cancellationToken)
    {
        int page = request.Page < 1 ? 1 : request.Page;
        int pageSize = request.PageSize switch
        {
            < 1 => 10,
            > 100 => 100,
            _ => request.PageSize
        };
        string term = (request.SearchTerm ?? string.Empty).Trim();
        if (term.Length > 100)
        {
            term = term[..100];
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string fromSql =
            """
            FROM [salesai].Opportunities AS o
            WHERE (
                @Search IS NULL
                OR @Search = ''
                OR LOWER(o.Title) LIKE '%' + LOWER(@Search) + '%')
            """;

        var filter = new { Search = term };
        int totalCount = await connection.ExecuteScalarAsync<int>($"SELECT COUNT(*) {fromSql};", filter);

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

        List<OpportunityRow> rows = (await connection.QueryAsync<OpportunityRow>(
            dataSql,
            new { Search = term, Offset = (page - 1) * pageSize, PageSize = pageSize })).AsList();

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
