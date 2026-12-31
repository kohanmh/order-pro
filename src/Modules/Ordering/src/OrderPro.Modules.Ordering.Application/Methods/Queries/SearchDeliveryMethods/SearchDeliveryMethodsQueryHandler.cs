using OrderPro.Modules.Ordering.Application.Methods.Queries.Persistence;
using OrderPro.Modules.Ordering.Domain.Methods;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Ordering.Application.Methods.Queries.SearchDeliveryMethods;

internal sealed class SearchDeliveryMethodsQueryHandler(
    IOrderMethodQueryRepository repository,
    IPricingQueryApi pricing)
    : IQueryHandler<SearchDeliveryMethodsQuery, SearchDeliveryMethodsResponse>
{
    private const int DefaultLimit = 20;
    private const int MaxLimit = 100;

    public async Task<Result<SearchDeliveryMethodsResponse>> Handle(
        SearchDeliveryMethodsQuery request,
        CancellationToken cancellationToken)
    {
        (_, int limit, string normalizedSearch) = PagingNormalizer.Normalize(1, request.Limit, request.Search, DefaultLimit);

        var cursor = DeliveryMethodSearchCursor.Decode(request.Cursor);
        if (!request.All && !string.IsNullOrWhiteSpace(request.Cursor) && cursor is null)
        {
            return Result.Failure<SearchDeliveryMethodsResponse>(MethodErrors.InvalidCursor);
        }

        string? search = normalizedSearch.Length == 0 ? null : normalizedSearch;

        Result<Guid[]?> allowed = await OrderMethodBranchFilter.AllowedIdsAsync(
            pricing,
            request.VendorBranchId,
            payment: false,
            cancellationToken);
        if (allowed.IsFailure)
        {
            return Result.Failure<SearchDeliveryMethodsResponse>(allowed.Error);
        }

        if (allowed.Value is { Length: 0 })
        {
            return new SearchDeliveryMethodsResponse([], null, false);
        }

        var items = (await repository.SearchDeliveryAsync(search, request.Active, allowed.Value, request.All ? null : cursor?.Name, request.All ? null : cursor?.Id, request.All ? MaxLimit : limit + 1, cancellationToken)).ToList();

        if (request.All)
        {
            return new SearchDeliveryMethodsResponse(
                items.Select(row => new SearchDeliveryMethodResponse(row.Id, row.Name)).ToArray(),
                null,
                false);
        }

        bool hasNextPage = items.Count > limit;
        if (hasNextPage)
        {
            items.RemoveAt(items.Count - 1);
        }

        DeliveryMethodRow? last = items.Count == 0 ? null : items[^1];
        string? nextCursor = hasNextPage && last is not null
            ? new DeliveryMethodSearchCursor(last.Name, last.Id).Encode()
            : null;

        return new SearchDeliveryMethodsResponse(
            items.Select(row => new SearchDeliveryMethodResponse(row.Id, row.Name)).ToArray(),
            nextCursor,
            hasNextPage);
    }

    internal sealed record DeliveryMethodRow(Guid Id, string Name);
}
