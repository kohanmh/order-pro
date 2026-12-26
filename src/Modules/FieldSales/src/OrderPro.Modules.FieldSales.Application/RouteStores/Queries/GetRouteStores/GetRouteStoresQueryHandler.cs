using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.FieldSales.Application.Abstractions.Customers;
using OrderPro.Modules.FieldSales.Application.RouteStores.Queries.Shared;

namespace OrderPro.Modules.FieldSales.Application.RouteStores.Queries.GetRouteStores;

internal sealed class GetRouteStoresQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICustomerStoreDirectory directory)
    : IQueryHandler<GetRouteStoresQuery, IReadOnlyList<RouteStoreListItemResponse>>
{
    public async Task<Result<IReadOnlyList<RouteStoreListItemResponse>>> Handle(
        GetRouteStoresQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                s.Id,
                s.Sequence,
                s.IsActive,
                s.StoreIsActive,
                s.RouteId,
                r.Name AS RouteName,
                s.StoreId,
                s.CustomerId
            FROM [fieldsales].RouteStores AS s
            LEFT JOIN [fieldsales].SalesRoutes AS r ON r.Id = s.RouteId
            WHERE (@RouteId IS NULL OR s.RouteId = @RouteId)
            ORDER BY s.Sequence, s.Id;
            """;

        List<RouteStoreListRow> rows = (await connection.QueryAsync<RouteStoreListRow>(new CommandDefinition(
            sql,
            new { request.RouteId }, cancellationToken: cancellationToken))).AsList();
        if (rows.Count == 0)
        {
            return Array.Empty<RouteStoreListItemResponse>();
        }

        (IReadOnlyDictionary<Guid, string> stores, IReadOnlyDictionary<Guid, string> customers) =
            await RouteStoreNameComposer.LoadAsync(
                directory,
                [.. rows.Select(row => row.StoreId)],
                [.. rows.Select(row => row.CustomerId)],
                request.AccessToken,
                cancellationToken);

        List<RouteStoreListItemResponse> items = [.. rows.Select(row => new RouteStoreListItemResponse(
            row.Id,
            row.Sequence,
            row.IsActive,
            row.StoreIsActive,
            new RouteStoreNamedRef(row.RouteId, row.RouteName ?? string.Empty),
            RouteStoreNameComposer.Named(row.StoreId, stores),
            RouteStoreNameComposer.Named(row.CustomerId, customers)))];

        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        if (term.Length == 0)
        {
            return items;
        }

        return items.Where(item => Matches(item, term)).ToList();
    }

    private static bool Matches(RouteStoreListItemResponse item, string term) =>
        Contains(item.Route.Name, term)
        || Contains(item.Store.Name, term)
        || Contains(item.Customer.Name, term)
        || Contains(item.Id.ToString(), term)
        || Contains(item.Route.Id.ToString(), term)
        || Contains(item.Store.Id.ToString(), term)
        || Contains(item.Customer.Id.ToString(), term);

    private static bool Contains(string? value, string term) =>
        !string.IsNullOrEmpty(value) && value.Contains(term, StringComparison.OrdinalIgnoreCase);

    private sealed record RouteStoreListRow(
        Guid Id,
        int Sequence,
        bool IsActive,
        bool StoreIsActive,
        Guid RouteId,
        string? RouteName,
        Guid StoreId,
        Guid CustomerId);
}
