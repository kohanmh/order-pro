using OrderPro.Modules.Identity.Domain.Roles;
using OrderPro.BuildingBlocks.Application.Pagination;

using OrderPro.Modules.Identity.Application.Roles.Queries;

namespace OrderPro.Modules.Identity.Application.Roles.Queries.List;

internal sealed class GetRolesQueryHandler(IRoleLookupQueryRepository queries)
    : IQueryHandler<GetRolesQuery, PaginatedResult<RoleItemResponse>>
{
    public async Task<Result<PaginatedResult<RoleItemResponse>>> Handle(
        GetRolesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);

        (int totalCount, IReadOnlyList<RoleListRow> pageRows) = await queries.GetPageAsync(term, page, pageSize, cancellationToken);
        var items = pageRows
            .Select(row => new RoleItemResponse(
                row.Id,
                row.Name,
                row.IsActive,
                row.UserCount,
                DisplayName((ApplicationType)row.Application),
                row.IsSystemic))
            .ToList();

        var pagedData = new PaginatedResult<RoleItemResponse>(items, page, pageSize, totalCount);

        return pagedData;
    }

    private static string DisplayName(ApplicationType type) => type switch
    {
        ApplicationType.Admin => "ادمین",
        ApplicationType.Customer => "مشتری",
        ApplicationType.Visitor => "ویزیتور",
        ApplicationType.Driver => "راننده",
        ApplicationType.All => "همه",
        _ => type.ToString()
    };

}

internal sealed record RoleListRow(
    int Id,
    string Name,
    bool IsActive,
    int UserCount,
    int Application,
    bool IsSystemic);
