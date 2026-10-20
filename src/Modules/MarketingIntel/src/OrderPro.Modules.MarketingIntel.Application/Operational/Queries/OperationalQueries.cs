using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Operational.Queries;

public sealed record OperationalRecord(Guid Id, string Kind, string Label, DateTime? OccurredAtUtc);
public sealed record ListOperationalRecordsQuery(string Kind) : IQuery<IReadOnlyList<OperationalRecord>>;

internal sealed class ListOperationalRecordsQueryHandler(IMarketingIntelRepository store)
    : IQueryHandler<ListOperationalRecordsQuery, IReadOnlyList<OperationalRecord>>
{
    public async Task<Result<IReadOnlyList<OperationalRecord>>> Handle(ListOperationalRecordsQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<OperationalRecord> rows = request.Kind switch
        {
            "webhooks" => (await store.ListWebhooksAsync(cancellationToken))
                .Select(item => new OperationalRecord(item.Id, "webhooks", item.Name, item.CreatedAtUtc)).ToArray(),
            "deliveries" => (await store.ListDeliveriesAsync(cancellationToken))
                .Select(item => new OperationalRecord(item.Id, "deliveries", item.Status.ToString(), item.UpdatedAtUtc)).ToArray(),
            "segment-memberships" => (await store.ListAllMembershipsAsync(cancellationToken))
                .Select(item => new OperationalRecord(item.Id, "segment-memberships", item.UserId.ToString("D"), item.AddedAtUtc)).ToArray(),
            "campaign-assignments" => (await store.ListAllAssignmentsAsync(cancellationToken))
                .Select(item => new OperationalRecord(item.Id, "campaign-assignments", item.UserId.ToString("D"), item.CreatedAtUtc)).ToArray(),
            "campaign-executions" => (await store.ListExecutionsAsync(cancellationToken))
                .Select(item => new OperationalRecord(
                    item.Id,
                    "campaign-executions",
                    string.IsNullOrWhiteSpace(item.SkipReason) ? item.Status.ToString() : $"{item.Status}:{item.SkipReason}",
                    item.UpdatedAtUtc)).ToArray(),
            "content" => (await store.ListAllDraftsAsync(cancellationToken))
                .Select(item => new OperationalRecord(item.Id, "content", item.Title, item.CreatedAtUtc)).ToArray(),
            "journey-runs" => (await store.ListJourneyRunsAsync(cancellationToken))
                .Select(item => new OperationalRecord(item.Id, "journey-runs", item.Status.ToString(), item.UpdatedAtUtc)).ToArray(),
            _ => Array.Empty<OperationalRecord>()
        };

        return request.Kind is "webhooks" or "deliveries" or "segment-memberships"
            or "campaign-assignments" or "campaign-executions" or "content" or "journey-runs"
            ? Result.Success<IReadOnlyList<OperationalRecord>>(rows)
            : Result.Failure<IReadOnlyList<OperationalRecord>>(MarketingIntelErrors.Invalid);
    }
}
