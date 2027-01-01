using OrderPro.Modules.MarketingIntel.Application.Blacklist.ReadModels;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.PublicApi;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Identity;

namespace OrderPro.Modules.MarketingIntel.Application.Blacklist.Queries;

internal sealed class ListBlacklistQueryHandler(
    IBlacklistQueryRepository queries,
    IUserDirectoryClient users,
    IIdentityUserDirectoryApi identity) : IQueryHandler<ListBlacklistQuery, PaginatedResult<ListedBlacklist>>
{
    public async Task<Result<PaginatedResult<ListedBlacklist>>> Handle(
        ListBlacklistQuery request,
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

        (int totalCount, IReadOnlyList<ListBlacklistRow> rows) = await queries.ListBlacklistAsync(search, page, pageSize, hasUserMatch, matchedUserIds, cancellationToken);

        IReadOnlyDictionary<Guid, string> userNames = await users.GetUserNamesAsync(
            [.. rows.Where(row => row.UserId is Guid id && id != Guid.Empty).Select(row => row.UserId!.Value).Distinct()],
            cancellationToken);

        List<ListedBlacklist> items =
        [
            .. rows.Select(row => new ListedBlacklist(
                row.Id,
                NamedOrNull(row.UserId, userNames),
                row.Destination,
                row.Reason,
                row.IsActive))
        ];

        return new PaginatedResult<ListedBlacklist>(items, page, pageSize, totalCount);
    }

    private static BlacklistNamedRef Named(Guid id, IReadOnlyDictionary<Guid, string> names) =>
        new(id, names.TryGetValue(id, out string? name) ? name : string.Empty);

    private static BlacklistNamedRef? NamedOrNull(Guid? id, IReadOnlyDictionary<Guid, string> names) =>
        id is Guid value && value != Guid.Empty ? Named(value, names) : null;
}
