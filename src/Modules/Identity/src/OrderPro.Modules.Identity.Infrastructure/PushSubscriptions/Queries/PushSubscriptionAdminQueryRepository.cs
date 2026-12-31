using OrderPro.Modules.Identity.Application.PushSubscriptions.Queries.GetNotificationContacts;
using OrderPro.Modules.Identity.Application.PushSubscriptions.Queries.GetAdminPushSubscriptions;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Identity.Application.PushSubscriptions.Queries;
using OrderPro.Modules.Identity.Application.PushSubscriptions.Queries.GetAdminPushSubscription;
using OrderPro.Modules.Identity.Domain.PushSubscriptions;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;

namespace OrderPro.Modules.Identity.Infrastructure.PushSubscriptions.Queries;

internal sealed class PushSubscriptionAdminQueryRepository(IDapperQueryExecutor<IdentityQueryModule> executor) : IPushSubscriptionAdminQueryRepository
{
    public Task<PushSubscriptionAdminResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                p.Id,
                p.UserId,
                u.Mobile AS UserMobile,
                LTRIM(RTRIM(ISNULL(u.FirstName, '') + N' ' + ISNULL(u.LastName, ''))) AS UserName,
                p.Endpoint AS EndpointHost,
                p.IsActive,
                p.CreatedAtUtc,
                p.UpdatedAtUtc
            FROM [identity].PushSubscriptions AS p
            LEFT JOIN [identity].Users AS u ON u.Id = p.UserId
            WHERE p.Id = @Id;
            """;
        return executor.QuerySingleOrDefaultAsync<PushSubscriptionAdminResponse>(QueryConsistency.Strong, "identity.PushSubscriptionAdmin.GetByIdAsync", sql, new { Id = id }, cancellationToken);
    }

    public Task<(int TotalCount, IReadOnlyList<PushSubscriptionAdminRow> Items)> GetPageAsync(string term, int page, int pageSize, CancellationToken cancellationToken)
    {
        const string baseSql =
            """
            FROM [identity].PushSubscriptions AS p
            LEFT JOIN [identity].Users AS u ON u.Id = p.UserId
            WHERE
                @Search IS NULL
                OR @Search = ''
                OR LOWER(ISNULL(u.Mobile, '')) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(ISNULL(u.Email, '')) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(ISNULL(u.FirstName, '')) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(ISNULL(u.LastName, '')) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(LTRIM(RTRIM(ISNULL(u.FirstName, '') + N' ' + ISNULL(u.LastName, ''))))
                    LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(ISNULL(u.Username, '')) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(ISNULL(p.Endpoint, '')) LIKE '%' + LOWER(@Search) + '%'
                OR CONVERT(nvarchar(36), p.Id) LIKE '%' + @Search + '%'
                OR CONVERT(nvarchar(36), p.UserId) LIKE '%' + @Search + '%'
            """;
        string dataSql =
            $"""
            SELECT
                p.Id,
                p.UserId,
                u.Mobile AS UserMobile,
                LTRIM(RTRIM(ISNULL(u.FirstName, '') + N' ' + ISNULL(u.LastName, ''))) AS UserName,
                p.Endpoint AS EndpointHost,
                p.IsActive,
                p.CreatedAtUtc,
                p.UpdatedAtUtc
            {baseSql}
            ORDER BY p.UpdatedAtUtc DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;
        string countSql = $"SELECT COUNT(*) {baseSql};";
        return executor.QueryPageAsync<PushSubscriptionAdminRow>(QueryConsistency.Eventual, "identity.PushSubscriptionAdmin.GetPageAsync", countSql + "\n" + dataSql, new { Search = term, Offset = (page - 1) * pageSize, PageSize = pageSize }, cancellationToken);
    }

    public Task<IReadOnlyList<NotificationContactRow>> GetContactsAsync(IReadOnlyList<Guid> ids, CancellationToken cancellationToken) =>
        ids.Count == 0 ? Task.FromResult<IReadOnlyList<NotificationContactRow>>([]) :
        executor.QueryAsync<NotificationContactRow>(QueryConsistency.Strong, "identity.PushSubscriptionAdmin.GetContactsAsync",
            "SELECT Id, Mobile, Email FROM [identity].Users WHERE Id IN @Ids;", new { Ids = ids }, cancellationToken);

    public Task<IReadOnlyList<PushSubscriptionResponse>> GetActiveByUserIdsAsync(IReadOnlyList<Guid> ids, CancellationToken cancellationToken) =>
        ids.Count == 0 ? Task.FromResult<IReadOnlyList<PushSubscriptionResponse>>([]) :
        executor.QueryAsync<PushSubscriptionResponse>(QueryConsistency.Strong, "identity.PushSubscriptionAdmin.GetActiveByUserIdsAsync",
            "SELECT Id, UserId, Endpoint, P256dh, Auth FROM [identity].PushSubscriptions WHERE IsActive = 1 AND UserId IN @Ids;", new { Ids = ids }, cancellationToken);

    public Task<IReadOnlyList<PushSubscriptionResponse>> GetActivePageAsync(Guid afterId, int take, CancellationToken cancellationToken) =>
        executor.QueryAsync<PushSubscriptionResponse>(QueryConsistency.Strong, "identity.PushSubscriptionAdmin.GetActivePageAsync",
            "SELECT TOP (@Take) Id, UserId, Endpoint, P256dh, Auth FROM [identity].PushSubscriptions WHERE IsActive = 1 AND Id > @AfterId ORDER BY Id;",
            new { AfterId = afterId, Take = take }, cancellationToken);
}
