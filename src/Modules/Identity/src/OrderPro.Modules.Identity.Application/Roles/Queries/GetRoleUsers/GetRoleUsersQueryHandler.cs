using OrderPro.BuildingBlocks.Application.Pagination;

using OrderPro.Modules.Identity.Application.Roles.Queries;

namespace OrderPro.Modules.Identity.Application.Roles.Queries.GetRoleUsers;

internal sealed class GetRoleUserQueryHandler(IRoleLookupQueryRepository queries)
    : IQueryHandler<GetRoleUserQuery, PaginatedResult<RoleUserResponse>>
{
    public async Task<Result<PaginatedResult<RoleUserResponse>>> Handle(
        GetRoleUserQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        (int totalCount, IReadOnlyList<RoleUserResponse> pageRows) = await queries.GetRoleUsersPageAsync(request.Id, term, page, pageSize, cancellationToken);
        var items = pageRows.ToList();

        return new PaginatedResult<RoleUserResponse>(items, page, pageSize, totalCount);
    }
}
