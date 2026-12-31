using OrderPro.BuildingBlocks.Application.Pagination;

using OrderPro.Modules.Identity.Application.Roles.Queries;

namespace OrderPro.Modules.Identity.Application.Roles.Queries.All;

internal sealed class GetAllRolesQueryHandler(IRoleLookupQueryRepository queries)
    : IQueryHandler<GetAllRolesQuery, List<AllRoleItemResponse>>
{
    public async Task<Result<List<AllRoleItemResponse>>> Handle(
    GetAllRolesQuery request,
    CancellationToken cancellationToken)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;



        var roles = (await queries.GetAllAsync(search, cancellationToken)).ToList();

        return roles;
    }
}
