using OrderPro.Modules.FieldSales.Application.RouteStores.Queries.Persistence;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.FieldSales.Application.Abstractions.Customers;
using OrderPro.Modules.FieldSales.Application.RouteStores.Queries.Shared;

namespace OrderPro.Modules.FieldSales.Application.RouteStores.Queries.GetRouteStores;

internal sealed class GetRouteStoresQueryHandler(
    IRouteStoreQueryRepository queries,
    ICustomerStoreDirectory directory)
    : IQueryHandler<GetRouteStoresQuery, IReadOnlyList<RouteStoreListItemResponse>>
{
    public async Task<Result<IReadOnlyList<RouteStoreListItemResponse>>> Handle(
        GetRouteStoresQuery request,
        CancellationToken cancellationToken)
    {
        List<RouteStoreListRow> rows = await queries.GetRouteStoresAsync(request, cancellationToken);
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


}
