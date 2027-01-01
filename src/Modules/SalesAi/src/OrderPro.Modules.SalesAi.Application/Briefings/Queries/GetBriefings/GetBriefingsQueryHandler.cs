using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.PublicApi;
using OrderPro.Modules.SalesAi.Application.Abstractions.Identity;

namespace OrderPro.Modules.SalesAi.Application.Briefings.Queries.GetBriefings;

internal sealed class GetBriefingsQueryHandler(
    IGetBriefingsQueryRepository repository,
    IUserDirectoryClient users,
    IIdentityUserDirectoryApi identity) : IQueryHandler<GetBriefingsQuery, PaginatedResult<BriefingItemResponse>>
{
    public async Task<Result<PaginatedResult<BriefingItemResponse>>> Handle(
        GetBriefingsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        Guid[] matchedUserIds = [];
        if (search is not null)
        {
            matchedUserIds =
            [
                .. (await identity.SearchUserIdsAsync(search, cancellationToken))
                    .Where(id => id != Guid.Empty)
                    .Distinct()
            ];
        }

        bool hasUserMatch = matchedUserIds.Length > 0;

        (int totalCount, List<GetBriefingsRow> rows) = await repository.ReadAsync(request, page, pageSize, search, hasUserMatch, matchedUserIds, cancellationToken);

        Guid[] visitorIds = [.. rows.Select(row => row.VisitorUserId).Where(id => id != Guid.Empty).Distinct()];
        IReadOnlyDictionary<Guid, string> names = await users.GetUserNamesAsync(visitorIds, cancellationToken);

        List<BriefingItemResponse> items =
        [
            .. rows.Select(row => new BriefingItemResponse(
                row.Id,
                new BriefingNamedRef(
                    row.VisitorUserId,
                    names.TryGetValue(row.VisitorUserId, out string? name) ? name : string.Empty),
                row.Title,
                row.MaxDiscountPercent,
                row.RevenueTarget,
                DateOnly.FromDateTime(row.BriefingDate),
                row.IsPublished))
        ];

        return new PaginatedResult<BriefingItemResponse>(items, page, pageSize, totalCount);
    }


}
