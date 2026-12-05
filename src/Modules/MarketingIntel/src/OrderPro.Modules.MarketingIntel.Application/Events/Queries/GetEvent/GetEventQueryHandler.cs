using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.HostReads;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Identity;
using OrderPro.Modules.MarketingIntel.Application.Events.Queries.ListEvents;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Events.Queries.GetEvent;

internal sealed class GetEventQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IUserDirectoryClient users,
    IHostDirectory host) : IQueryHandler<GetEventQuery, EventResponse>
{
    public async Task<Result<EventResponse>> Handle(GetEventQuery request, CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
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

        EventRow? row = await connection.QuerySingleOrDefaultAsync<EventRow>(
            new CommandDefinition(sql, new { request.Id }, cancellationToken: cancellationToken));
        if (row is null)
        {
            return Result.Failure<EventResponse>(MarketingIntelErrors.NotFound);
        }

        IReadOnlyDictionary<Guid, string> userNames = await users.GetUserNamesAsync(
            row.UserId is Guid userId && userId != Guid.Empty ? [userId] : [],
            cancellationToken);
        IReadOnlyDictionary<Guid, string> customerNames = await ListEventsQueryHandler.LoadCustomerNamesAsync(
            host,
            row.CustomerId is Guid customerId && customerId != Guid.Empty ? [customerId] : [],
            cancellationToken);
        IReadOnlyDictionary<Guid, string> storeNames = await ListEventsQueryHandler.LoadStoreNamesAsync(
            host,
            row.StoreId is Guid storeId && storeId != Guid.Empty ? [storeId] : [],
            cancellationToken);

        return new EventResponse(
            row.Id,
            CustomerEventLabels.TypeToPersian(row.Name),
            ListEventsQueryHandler.NamedOrNull(row.UserId, userNames),
            ListEventsQueryHandler.NamedOrNull(row.CustomerId, customerNames),
            ListEventsQueryHandler.NamedOrNull(row.StoreId, storeNames),
            CustomerEventLabels.SourceToPersian(row.Source),
            row.IdempotencyScope,
            row.SessionKey,
            row.PayloadJson,
            row.EventKey,
            row.OccurredAtUtc,
            row.CreatedAtUtc);
    }

    private sealed record EventRow(
        Guid Id,
        string Name,
        Guid? CustomerId,
        Guid? UserId,
        Guid? StoreId,
        string Source,
        string IdempotencyScope,
        string SessionKey,
        string PayloadJson,
        string? EventKey,
        DateTime OccurredAtUtc,
        DateTime CreatedAtUtc);
}
