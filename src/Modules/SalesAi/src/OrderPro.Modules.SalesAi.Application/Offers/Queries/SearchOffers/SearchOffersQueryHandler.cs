using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Domain;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.SalesAi.Application.Offers.Queries.SearchOffers;

internal sealed class SearchOffersQueryHandler(ISearchOffersQueryRepository repository)
    : IQueryHandler<SearchOffersQuery, SearchOffersResponse>
{
    private const int DefaultLimit = 20;

    public async Task<Result<SearchOffersResponse>> Handle(
        SearchOffersQuery request,
        CancellationToken cancellationToken)
    {
        (_, int limit, string normalizedSearch) = PagingNormalizer.Normalize(1, request.Limit, request.Search, DefaultLimit);
        var cursor = OfferSearchCursor.Decode(request.Cursor);
        if (!string.IsNullOrWhiteSpace(request.Cursor) && cursor is null)
        {
            return Result.Failure<SearchOffersResponse>(SalesAiErrors.InvalidCursor);
        }

        string? search = normalizedSearch.Length == 0 ? null : normalizedSearch;
        List<SearchOffersRow> items = await repository.ReadAsync(search, cursor, limit, cancellationToken);

        bool hasNextPage = items.Count > limit;
        if (hasNextPage)
        {
            items.RemoveAt(items.Count - 1);
        }

        string? nextCursor = hasNextPage && items.Count > 0
            ? new OfferSearchCursor(items[^1].CreatedAtUtc, items[^1].Id).Encode()
            : null;

        return new SearchOffersResponse(
            [.. items.Select(row => new SearchOfferResponse(row.Id, DisplayName(row)))],
            nextCursor,
            hasNextPage);
    }

    private static string DisplayName(SearchOffersRow row) =>
        string.IsNullOrWhiteSpace(row.Pitch) ? OfferLabels.KindToPersian(row.OfferKind) : row.Pitch.Trim();


}
