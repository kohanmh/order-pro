
using OrderPro.Modules.Identity.Application.Users.Queries;

namespace OrderPro.Modules.Identity.Application.Users.Queries.GetUsersByIds;

internal sealed class GetUsersByIdsQueryHandler(IUserLookupQueryRepository queries)
    : IQueryHandler<GetUsersByIdsQuery, IReadOnlyList<UserLookupResponse>>
{
    public async Task<Result<IReadOnlyList<UserLookupResponse>>> Handle(
        GetUsersByIdsQuery request,
        CancellationToken cancellationToken)
    {
        Guid[] ids = request.Ids.Where(id => id != Guid.Empty).Distinct().ToArray();
        if (ids.Length == 0)
        {
            return Array.Empty<UserLookupResponse>();
        }


        var rows = (await queries.GetUsersByIdsAsync(ids, cancellationToken)).ToList();

        return rows;
    }
}
