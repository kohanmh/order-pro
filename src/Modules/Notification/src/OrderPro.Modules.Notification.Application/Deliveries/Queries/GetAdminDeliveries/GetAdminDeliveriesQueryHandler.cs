using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.PublicApi;
using OrderPro.Modules.Notification.Domain.Deliveries;

namespace OrderPro.Modules.Notification.Application.Deliveries.Queries.GetAdminDeliveries;

internal sealed class GetAdminDeliveriesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IIdentityApi identity)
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

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string filters =
            """
            FROM [notification].Deliveries AS d
            WHERE (@Channel IS NULL OR d.Channel = @Channel)
              AND (@Status IS NULL OR d.Status = @Status)
              AND (@CorrelationId IS NULL OR d.CorrelationId = @CorrelationId)
              AND (@FromUtc IS NULL OR d.CreatedAtUtc >= @FromUtc)
              AND (@ToUtc IS NULL OR d.CreatedAtUtc <= @ToUtc)
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), d.Id) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), d.UserId) LIKE N'%' + @Search + N'%'
                    OR LOWER(d.Channel) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(d.Status) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(d.Provider) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(ISNULL(d.CorrelationId, N'')) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(d.ExternalId) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(d.ErrorCode) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(d.Purpose) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(ISNULL(d.LastError, N'')) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(ISNULL(d.Destination, N'')) LIKE N'%' + LOWER(@Search) + N'%'
                    OR (@HasUserMatch = 1 AND d.UserId IN @UserIds)
                  )
            """;
        var parameters = new
        {
            Channel = string.IsNullOrWhiteSpace(request.Channel) ? null : request.Channel.Trim(),
            Status = string.IsNullOrWhiteSpace(request.Status) ? null : request.Status.Trim(),
            CorrelationId = string.IsNullOrWhiteSpace(request.CorrelationId) ? null : request.CorrelationId.Trim(),
            request.FromUtc,
            request.ToUtc,
            Search = search,
            HasUserMatch = hasUserMatch ? 1 : 0,
            UserIds = hasUserMatch ? matchedUserIds : [Guid.Empty],
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            $"SELECT COUNT(1) {filters};",
            parameters, cancellationToken: cancellationToken));

        IEnumerable<DeliveryAdminRow> rows = await connection.QueryAsync<DeliveryAdminRow>(new CommandDefinition(
            $"""
             SELECT
                 d.Id,
                 d.Channel,
                 d.Status,
                 d.UserId,
                 d.Provider,
                 d.CorrelationId,
                 d.ExternalId,
                 d.ErrorCode,
                 d.Purpose,
                 d.Destination,
                 d.AttemptCount,
                 d.NextAttemptAtUtc,
                 d.LastError,
                 d.CreatedAtUtc
             {filters}
             ORDER BY d.CreatedAtUtc DESC, d.Id DESC
             OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
             """,
            parameters, cancellationToken: cancellationToken));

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

    private sealed record DeliveryAdminRow(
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
}
