using OrderPro.Modules.Ordering.Application.Admin.Queries.Persistence;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Ordering.Application.Shipments;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminSubstitutions;

internal sealed class GetAdminSubstitutionsQueryHandler(
    IAdminQueryRepository repository,
    ICatalogProductDirectoryApi catalog)
    : IQueryHandler<GetAdminSubstitutionsQuery, PaginatedResult<ProductSubstitutionResponse>>
{
    public async Task<Result<PaginatedResult<ProductSubstitutionResponse>>> Handle(
        GetAdminSubstitutionsQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        Guid[] matchedProductIds = [];
        if (search is not null)
        {
            matchedProductIds =
            [
                .. (await catalog.SearchProductIdsAsync(search, includeInactive: true, cancellationToken))
                    .Where(item => item != Guid.Empty)
                    .Distinct()
            ];
        }

        bool hasProductMatch = matchedProductIds.Length > 0;
        string[] matchedStatuses = search is null ? [] : OrderingStatusDisplay.SubstitutionStatusesMatching(search);
        bool hasStatusMatch = matchedStatuses.Length > 0;

        (int totalCount, IReadOnlyList<ProductSubstitutionResponse> rows) = await repository.GetAdminSubstitutionsAsync(search, hasProductMatch, matchedProductIds, hasStatusMatch, matchedStatuses, page, pageSize, cancellationToken);
        List<ProductSubstitutionResponse> items =
        [
            .. rows.Select(row => row with { Status = OrderingStatusDisplay.Substitution(row.Status) })
        ];
        return new PaginatedResult<ProductSubstitutionResponse>(items, page, pageSize, totalCount);
    }
}
