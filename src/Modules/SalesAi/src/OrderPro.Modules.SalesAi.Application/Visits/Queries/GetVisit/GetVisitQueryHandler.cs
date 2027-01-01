using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Application.Abstractions.Customers;
using OrderPro.Modules.SalesAi.Application.Abstractions.Identity;
using OrderPro.Modules.SalesAi.Application.Visits.Queries.ListVisits;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Visits.Queries.GetVisit;

internal sealed class GetVisitQueryHandler(
    IGetVisitQueryRepository repository,
    ICustomerDirectoryClient customers,
    IUserDirectoryClient users) : IQueryHandler<GetVisitQuery, VisitResponse>
{
    public async Task<Result<VisitResponse>> Handle(GetVisitQuery request, CancellationToken cancellationToken)
    {
        GetVisitRow? row = await repository.ReadAsync(request, cancellationToken);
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


}
