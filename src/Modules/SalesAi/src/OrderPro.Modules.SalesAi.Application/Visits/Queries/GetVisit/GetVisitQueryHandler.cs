using System.Data.Common;
using System.Text.Json;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Application.Abstractions.Customers;
using OrderPro.Modules.SalesAi.Application.Abstractions.Identity;
using OrderPro.Modules.SalesAi.Application.Visits.Queries.ListVisits;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Visits.Queries.GetVisit;

internal sealed class GetVisitQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICustomerDirectoryClient customers,
    IUserDirectoryClient users) : IQueryHandler<GetVisitQuery, VisitResponse>
{
    public async Task<Result<VisitResponse>> Handle(GetVisitQuery request, CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                v.Id,
                v.VisitorUserId,
                v.CustomerId,
                v.StoreId,
                v.BriefingId,
                v.OpportunityId,
                v.JourneyRunId,
                v.StartsAtUtc,
                v.EndsAtUtc,
                v.Status,
                v.Channel,
                v.DraftLinesJson,
                v.DraftPreparedAtUtc,
                v.NotifiedAtUtc,
                v.OpenedAtUtc,
                v.CompletedAtUtc,
                v.Outcome,
                v.OutreachJson,
                v.FollowupJson,
                v.MetadataJson,
                v.CreatedAtUtc,
                v.UpdatedAtUtc,
                b.Title AS BriefingTitle,
                o.Title AS OpportunityTitle
            FROM [salesai].VisitSlots AS v
            LEFT JOIN [salesai].Briefings AS b ON b.Id = v.BriefingId
            LEFT JOIN [salesai].Opportunities AS o ON o.Id = v.OpportunityId
            WHERE v.Id = @Id
              AND (@VisitorUserId IS NULL OR v.VisitorUserId = @VisitorUserId)
              AND (@CustomerId IS NULL OR v.CustomerId = @CustomerId)
              AND (@StoreId IS NULL OR v.StoreId = @StoreId);
            """;

        VisitRow? row = await connection.QuerySingleOrDefaultAsync<VisitRow>(
            new CommandDefinition(sql, request, cancellationToken: cancellationToken));
        if (row is null)
        {
            return Result.Failure<VisitResponse>(SalesAiErrors.NotFound);
        }

        Guid[] storeIds = row.StoreId is Guid storeId && storeId != Guid.Empty ? [storeId] : [];
        Guid[] customerIds = row.CustomerId is Guid customerId && customerId != Guid.Empty ? [customerId] : [];

        Task<IReadOnlyDictionary<Guid, string>> visitorNamesTask =
            users.GetUserNamesAsync([row.VisitorUserId], cancellationToken);
        Task<IReadOnlyDictionary<Guid, string>> customerNamesTask =
            customers.GetCustomerNamesAsync(customerIds, cancellationToken);
        Task<IReadOnlyDictionary<Guid, string>> storeNamesTask =
            customers.GetStoreNamesAsync(storeIds, cancellationToken);

        await Task.WhenAll(visitorNamesTask, customerNamesTask, storeNamesTask);

        IReadOnlyDictionary<Guid, string> visitorNames = await visitorNamesTask;
        IReadOnlyDictionary<Guid, string> customerNames = await customerNamesTask;
        IReadOnlyDictionary<Guid, string> storeNames = await storeNamesTask;

        return new VisitResponse(
            row.Id,
            Named(row.VisitorUserId, visitorNames),
            NamedOrNull(row.CustomerId, customerNames),
            NamedOrNull(row.StoreId, storeNames),
            NamedOrNull(row.BriefingId, row.BriefingTitle ?? string.Empty),
            NamedOrNull(row.OpportunityId, row.OpportunityTitle ?? string.Empty),
            EmptyToNull(row.JourneyRunId),
            row.StartsAtUtc,
            row.EndsAtUtc,
            row.Status,
            row.Channel,
            ParseJson(row.DraftLinesJson, "[]"),
            row.DraftPreparedAtUtc,
            row.NotifiedAtUtc,
            row.OpenedAtUtc,
            row.CompletedAtUtc,
            row.Outcome,
            ParseJson(row.OutreachJson, "{}"),
            ParseJson(row.FollowupJson, "{}"),
            ParseJson(row.MetadataJson, "{}"),
            row.CreatedAtUtc,
            row.UpdatedAtUtc);
    }

    private static VisitNamedRef Named(Guid id, IReadOnlyDictionary<Guid, string> names) =>
        new(id, names.TryGetValue(id, out string? name) ? name : string.Empty);

    private static VisitNamedRef? NamedOrNull(Guid? id, IReadOnlyDictionary<Guid, string> names) =>
        id is Guid value && value != Guid.Empty ? Named(value, names) : null;

    private static VisitNamedRef? NamedOrNull(Guid? id, string name) =>
        id is Guid value && value != Guid.Empty ? new VisitNamedRef(value, name) : null;

    private static Guid? EmptyToNull(Guid? id) =>
        id is Guid value && value != Guid.Empty ? value : null;

    private static JsonElement ParseJson(string? json, string fallback)
    {
        string text = string.IsNullOrWhiteSpace(json) ? fallback : json;
        try
        {
            using var document = JsonDocument.Parse(text);
            return document.RootElement.Clone();
        }
        catch (JsonException)
        {
            using var document = JsonDocument.Parse(fallback);
            return document.RootElement.Clone();
        }
    }

    private sealed record VisitRow(
        Guid Id,
        Guid VisitorUserId,
        Guid? CustomerId,
        Guid? StoreId,
        Guid? BriefingId,
        Guid? OpportunityId,
        Guid? JourneyRunId,
        DateTime StartsAtUtc,
        DateTime EndsAtUtc,
        string Status,
        string Channel,
        string DraftLinesJson,
        DateTime? DraftPreparedAtUtc,
        DateTime? NotifiedAtUtc,
        DateTime? OpenedAtUtc,
        DateTime? CompletedAtUtc,
        string Outcome,
        string OutreachJson,
        string FollowupJson,
        string MetadataJson,
        DateTime CreatedAtUtc,
        DateTime UpdatedAtUtc,
        string? BriefingTitle,
        string? OpportunityTitle);
}
