using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

using OrderPro.Modules.Identity.Application.Users.Queries;

namespace OrderPro.Modules.Identity.Application.Users.Queries.SearchUserIds;

internal sealed class SearchUserIdsQueryHandler(IUserLookupQueryRepository queries)
    : IQueryHandler<SearchUserIdsQuery, IReadOnlyList<Guid>>
{
    public async Task<Result<IReadOnlyList<Guid>>> Handle(
        SearchUserIdsQuery request,
        CancellationToken cancellationToken)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        if (term.Length == 0)
        {
            return Array.Empty<Guid>();
        }


        var ids = (await queries.SearchIdsAsync(term, cancellationToken)).ToList();
        return ids;
    }
}
