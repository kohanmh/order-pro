using OrderPro.Modules.MarketingIntel.Infrastructure.Database.Queries;
using OrderPro.Modules.MarketingIntel.Application.Customer360.Queries.Customers360;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.MarketingIntel.Application.Events.Queries;
using OrderPro.Modules.MarketingIntel.Application.Events.Queries.GetEvent;
using OrderPro.Modules.MarketingIntel.Application.Events.Queries.ListEvents;
using OrderPro.Modules.MarketingIntel.Application.Events.ReadModels;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Events.Queries;

internal sealed class EventsQueryRepository(IDapperQueryExecutor<MarketingIntelQueryModule> executor)
    : IEventsQueryRepository
{
    public async Task<GetEventRow?> GetEventAsync(Guid id, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                e.Id,
                e.Name,
                e.CustomerId,
                e.UserId,
                e.StoreId,
                e.Source,
                e.IdempotencyScope,
                e.SessionKey,
                e.PayloadJson,
                e.EventKey,
                e.OccurredAtUtc,
                e.CreatedAtUtc
            FROM [marketingintel].[CustomerEvents] AS e
            WHERE e.Id = @Id;
            """;

        GetEventRow? row = await executor.QuerySingleOrDefaultAsync<GetEventRow>(
            QueryConsistency.Strong, "MarketingIntel.GetEvent", sql, new { Id = id }, cancellationToken);
        return row;
    }

    public async Task<IReadOnlyList<ListEventsRow>> ListEventsAsync(string? search, string? eventType, int take, bool hasUserMatch, bool hasCustomerMatch, bool hasStoreMatch, bool hasTypeMatch, bool hasSourceMatch, Guid[] matchedUserIds, Guid[] matchedCustomerIds, Guid[] matchedStoreIds, string[] matchedTypes, string[] matchedSources, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT TOP (@Take)
                e.Id,
                e.Name,
                e.CustomerId,
                e.UserId,
                e.StoreId,
                e.Source,
                e.OccurredAtUtc
            FROM [marketingintel].[CustomerEvents] AS e
            WHERE (@EventType IS NULL OR e.Name = @EventType)
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), e.Id) LIKE N'%' + @Search + N'%'
                    OR LOWER(e.Name) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(e.Source) LIKE N'%' + LOWER(@Search) + N'%'
                    OR CONVERT(nvarchar(36), e.UserId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), e.CustomerId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), e.StoreId) LIKE N'%' + @Search + N'%'
                    OR (@HasUserMatch = 1 AND e.UserId IN @UserIds)
                    OR (@HasCustomerMatch = 1 AND e.CustomerId IN @CustomerIds)
                    OR (@HasStoreMatch = 1 AND e.StoreId IN @StoreIds)
                    OR (@HasTypeMatch = 1 AND e.Name IN @Types)
                    OR (@HasSourceMatch = 1 AND e.Source IN @Sources)
                  )
            ORDER BY e.OccurredAtUtc DESC, e.Id DESC;
            """;

        IReadOnlyList<ListEventsRow> rows = await executor.QueryAsync<ListEventsRow>(
            QueryConsistency.Eventual, "MarketingIntel.ListEvents", sql,
                new
                {
                    Take = take,
                    EventType = eventType,
                    Search = search,
                    HasUserMatch = hasUserMatch ? 1 : 0,
                    HasCustomerMatch = hasCustomerMatch ? 1 : 0,
                    HasStoreMatch = hasStoreMatch ? 1 : 0,
                    HasTypeMatch = hasTypeMatch ? 1 : 0,
                    HasSourceMatch = hasSourceMatch ? 1 : 0,
                    UserIds = hasUserMatch ? matchedUserIds : [Guid.Empty],
                    CustomerIds = hasCustomerMatch ? matchedCustomerIds : [Guid.Empty],
                    StoreIds = hasStoreMatch ? matchedStoreIds : [Guid.Empty],
                    Types = hasTypeMatch ? matchedTypes : [string.Empty],
                    Sources = hasSourceMatch ? matchedSources : [string.Empty]
                }, cancellationToken);
        return rows;
    }

    public Task<IReadOnlyList<Customer360Event>> ListEventsForUserAsync(Guid userId, int take, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT TOP (@Take) Id, Name, CustomerId, UserId, OccurredAtUtc
            FROM [marketingintel].[CustomerEvents]
            WHERE UserId = @UserId
            ORDER BY OccurredAtUtc DESC;
            """;
        return executor.QueryAsync<Customer360Event>(
            QueryConsistency.Strong, "MarketingIntel.ListEventsForUser", sql, new { UserId = userId, Take = take }, cancellationToken);
    }
}
