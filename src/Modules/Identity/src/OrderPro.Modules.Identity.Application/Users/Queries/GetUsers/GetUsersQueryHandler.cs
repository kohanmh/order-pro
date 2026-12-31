using OrderPro.BuildingBlocks.Application.Pagination;

using OrderPro.Modules.Identity.Application.Users.Queries;

namespace OrderPro.Modules.Identity.Application.Users.Queries.GetUsers;

internal sealed class GetUsersQueryHandler(IUserLookupQueryRepository queries)
    : IQueryHandler<GetUsersQuery, PaginatedResult<UserItemResponse>>
{
    public async Task<Result<PaginatedResult<UserItemResponse>>> Handle(
        GetUsersQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);

        (int totalCount, IReadOnlyList<UserItemResponse> pageRows) = await queries.GetPageAsync(term, page, pageSize, cancellationToken);
        var items = pageRows.ToList();

        return new PaginatedResult<UserItemResponse>(items, page, pageSize, totalCount);
    }
}
