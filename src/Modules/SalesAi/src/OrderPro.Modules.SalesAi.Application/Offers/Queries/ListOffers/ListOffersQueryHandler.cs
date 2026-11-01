using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Application.Abstractions.Catalog;
using OrderPro.Modules.SalesAi.Application.Abstractions.Customers;
using OrderPro.Modules.SalesAi.Application.Offers;

namespace OrderPro.Modules.SalesAi.Application.Offers.Queries.ListOffers;

internal sealed class ListOffersQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICustomerDirectoryClient customers,
    ICatalogProductClient catalog) : IQueryHandler<ListOffersQuery, PaginatedResult<ListedOffer>>
{
    public async Task<Result<PaginatedResult<ListedOffer>>> Handle(
        ListOffersQuery request,
        CancellationToken cancellationToken)
    {
        int page = request.Page < 1 ? 1 : request.Page;
        int pageSize = request.PageSize switch
        {
            < 1 => 10,
            > 100 => 100,
            _ => request.PageSize
        };

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string fromSql =
            """
            FROM [salesai].Offers AS o
            WHERE (@CustomerId IS NULL OR o.CustomerId = @CustomerId)
              AND (@StoreId IS NULL OR o.StoreId = @StoreId)
              AND (@UserId IS NULL OR o.UserId IS NULL OR o.UserId = @UserId)
            """;
        var parameters = new
        {
            request.CustomerId,
            request.StoreId,
            request.UserId,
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
