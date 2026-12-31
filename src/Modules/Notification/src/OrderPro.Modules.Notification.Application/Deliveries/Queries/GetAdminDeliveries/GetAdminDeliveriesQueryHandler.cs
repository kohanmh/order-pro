using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.PublicApi;
using OrderPro.Modules.Notification.Domain.Deliveries;

namespace OrderPro.Modules.Notification.Application.Deliveries.Queries.GetAdminDeliveries;

internal sealed class GetAdminDeliveriesQueryHandler(
    IDeliveryAdminQueryRepository repository,
    IIdentityUserDirectoryApi identity)
    : IQueryHandler<GetAdminDeliveriesQuery, PaginatedResult<DeliveryAdminResponse>>
{
    public async Task<Result<PaginatedResult<DeliveryAdminResponse>>> Handle(
        GetAdminDeliveriesQuery request,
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

        var filter = new DeliveryAdminFilter(
            string.IsNullOrWhiteSpace(request.Channel) ? null : request.Channel.Trim(),
            string.IsNullOrWhiteSpace(request.Status) ? null : request.Status.Trim(),
            string.IsNullOrWhiteSpace(request.CorrelationId) ? null : request.CorrelationId.Trim(),
            request.FromUtc, request.ToUtc, search, hasUserMatch ? 1 : 0,
            hasUserMatch ? matchedUserIds : [Guid.Empty], (page - 1) * pageSize, pageSize);

        int totalCount = await repository.CountAsync(filter, cancellationToken);
        IReadOnlyList<DeliveryAdminRow> rows = await repository.ListAsync(filter, cancellationToken);

        List<DeliveryAdminResponse> items = [.. rows.Select(row => new DeliveryAdminResponse(
            row.Id,
            row.Channel,
            row.Status,
            row.UserId,
            row.Provider,
            row.CorrelationId,
            row.ExternalId,
            row.ErrorCode,
            row.Purpose,
            Delivery.MaskDestination(row.Destination),
            row.AttemptCount,
            row.NextAttemptAtUtc,
            row.LastError,
            row.CreatedAtUtc))];

        return new PaginatedResult<DeliveryAdminResponse>(items, page, pageSize, totalCount);
    }

}

internal sealed record DeliveryAdminRow(
        Guid Id,
        string Channel,
        string Status,
        Guid? UserId,
        string Provider,
        string? CorrelationId,
        string ExternalId,
        string ErrorCode,
        string Purpose,
        string Destination,
        int AttemptCount,
        DateTime? NextAttemptAtUtc,
        string? LastError,
        DateTime CreatedAtUtc);

internal sealed record DeliveryAdminFilter(string? Channel, string? Status, string? CorrelationId, DateTime? FromUtc,
    DateTime? ToUtc, string? Search, int HasUserMatch, Guid[] UserIds, int Offset, int PageSize);

internal interface IDeliveryAdminQueryRepository : IQueryRepository
{
    Task<int> CountAsync(DeliveryAdminFilter filter, CancellationToken cancellationToken);
    Task<IReadOnlyList<DeliveryAdminRow>> ListAsync(DeliveryAdminFilter filter, CancellationToken cancellationToken);
}