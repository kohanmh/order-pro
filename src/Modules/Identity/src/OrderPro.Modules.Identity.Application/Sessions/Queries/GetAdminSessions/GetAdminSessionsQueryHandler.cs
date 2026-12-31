using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Identity.Application.Devices;

using OrderPro.Modules.Identity.Application.Session.Queries;

namespace OrderPro.Modules.Identity.Application.Session.Queries.GetAdminSessions;

internal sealed class GetAdminSessionsQueryHandler(ISessionAdminQueryRepository queries)
    : IQueryHandler<GetAdminSessionsQuery, PaginatedResult<SessionAdminItemResponse>>
{
    public async Task<Result<PaginatedResult<SessionAdminItemResponse>>> Handle(
        GetAdminSessionsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        (int totalCount, IReadOnlyList<SessionPageRow> pageRows) = await queries.GetPageAsync(term, page, pageSize, cancellationToken);
        var rows = pageRows.ToList();

        List<SessionAdminItemResponse> items =
        [
            .. rows.Select(row => new SessionAdminItemResponse(
                row.Id,
                row.UserId,
                row.UserMobile,
                row.UserName,
                row.DeviceId,
                DeviceDisplayName.ForList(row.DeviceName),
                row.ClientType,
                row.Status,
                row.IpAddress,
                row.UserAgent,
                row.IsActive,
                row.CreatedAtUtc,
                row.LastSeenUtc,
                row.ExpiresAtUtc))
        ];

        return new PaginatedResult<SessionAdminItemResponse>(items, page, pageSize, totalCount);
    }
}

internal sealed record SessionPageRow(
    Guid Id,
    Guid UserId,
    string? UserMobile,
    string? UserName,
    Guid? DeviceId,
    string? DeviceName,
    string ClientType,
    string Status,
    string? IpAddress,
    string? UserAgent,
    bool IsActive,
    DateTime CreatedAtUtc,
    DateTime? LastSeenUtc,
    DateTime ExpiresAtUtc);
