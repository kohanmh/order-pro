using OrderPro.BuildingBlocks.Application.Pagination;

using OrderPro.Modules.Identity.Application.PushSubscriptions.Queries;

namespace OrderPro.Modules.Identity.Application.PushSubscriptions.Queries.GetAdminPushSubscriptions;

public sealed record GetAdminPushSubscriptionsQuery(int Page, int PageSize, string SearchTerm = "")
    : IQuery<PaginatedResult<PushSubscriptionAdminItemResponse>>;

public sealed record PushSubscriptionAdminItemResponse(
    Guid Id,
    Guid UserId,
    string? UserMobile,
    string? UserName,
    string EndpointHost,
    bool IsActive,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);

internal sealed class GetAdminPushSubscriptionsQueryHandler(IPushSubscriptionAdminQueryRepository queries)
    : IQueryHandler<GetAdminPushSubscriptionsQuery, PaginatedResult<PushSubscriptionAdminItemResponse>>
{
    public async Task<Result<PaginatedResult<PushSubscriptionAdminItemResponse>>> Handle(
        GetAdminPushSubscriptionsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);

        (int totalCount, IReadOnlyList<PushSubscriptionAdminRow> pageRows) = await queries.GetPageAsync(term, page, pageSize, cancellationToken);
        var rows = pageRows.ToList();

        var items = rows.Select(row => new PushSubscriptionAdminItemResponse(
            row.Id,
            row.UserId,
            row.UserMobile,
            row.UserName,
            HostOf(row.EndpointHost),
            row.IsActive,
            row.CreatedAtUtc,
            row.UpdatedAtUtc)).ToList();

        return new PaginatedResult<PushSubscriptionAdminItemResponse>(items, page, pageSize, totalCount);
    }

    private static string HostOf(string? endpoint)
    {
        if (Uri.TryCreate(endpoint, UriKind.Absolute, out Uri? uri) && !string.IsNullOrWhiteSpace(uri.Host))
        {
            return uri.Host;
        }

        return "—";
    }

}

internal sealed record PushSubscriptionAdminRow(
    Guid Id,
    Guid UserId,
    string? UserMobile,
    string? UserName,
    string EndpointHost,
    bool IsActive,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);
