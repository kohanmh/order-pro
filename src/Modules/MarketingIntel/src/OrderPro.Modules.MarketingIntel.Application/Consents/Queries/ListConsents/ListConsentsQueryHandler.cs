using OrderPro.Modules.MarketingIntel.Application.Consents.Queries;
using OrderPro.Modules.MarketingIntel.Application.Consents.ReadModels;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.PublicApi;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Identity;

namespace OrderPro.Modules.MarketingIntel.Application.Consents.Queries.ListConsents;

internal sealed class ListConsentsQueryHandler(
    IConsentsQueryRepository queries,
    IUserDirectoryClient users,
    IIdentityUserDirectoryApi identity) : IQueryHandler<ListConsentsQuery, PaginatedResult<ListedConsent>>
{
    public async Task<Result<PaginatedResult<ListedConsent>>> Handle(
        ListConsentsQuery request,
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

        (int totalCount, IReadOnlyList<ListConsentsRow> rows) = await queries.ListConsentsAsync(search, page, pageSize, hasUserMatch, matchedUserIds, cancellationToken);

        IReadOnlyDictionary<Guid, string> userNames = await users.GetUserNamesAsync(
            [.. rows.Where(row => row.UserId is Guid id && id != Guid.Empty).Select(row => row.UserId!.Value).Distinct()],
            cancellationToken);

        List<ListedConsent> items =
        [
            .. rows.Select(row => new ListedConsent(
                row.Id,
                NamedOrNull(row.UserId, userNames),
                row.Destination,
                row.Purpose,
                row.Channel,
                row.Decision,
                row.RecordedAtUtc,
                row.GrantedAtUtc,
                row.RevokedAtUtc))
        ];

        return new PaginatedResult<ListedConsent>(items, page, pageSize, totalCount);
    }

    internal static ConsentNamedRef Named(Guid id, IReadOnlyDictionary<Guid, string> names) =>
        new(id, names.TryGetValue(id, out string? name) ? name : string.Empty);

    internal static ConsentNamedRef? NamedOrNull(Guid? id, IReadOnlyDictionary<Guid, string> names) =>
        id is Guid value && value != Guid.Empty ? Named(value, names) : null;
}
