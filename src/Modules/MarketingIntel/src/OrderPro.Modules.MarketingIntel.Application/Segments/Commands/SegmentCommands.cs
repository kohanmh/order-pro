using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Ordering;
using OrderPro.Modules.MarketingIntel.Application.Segments;

namespace OrderPro.Modules.MarketingIntel.Application.Segments.Commands;

public sealed record PreviewSegmentCommand(Guid? SegmentId, string? RuleJson) : ICommand<SegmentPreview>;

internal sealed class PreviewSegmentCommandHandler(
    IMarketingIntelRepository store,
    IDateTimeProvider clock,
    IOrderStatsClient orderStats)
    : ICommandHandler<PreviewSegmentCommand, SegmentPreview>
{
    public async Task<Result<SegmentPreview>> Handle(PreviewSegmentCommand request, CancellationToken cancellationToken)
    {
        string json = request.RuleJson ?? "{}";
        if (request.SegmentId is Guid id)
        {
            SegmentDefinition? segment = await store.GetSegmentAsync(id, cancellationToken);
            if (segment is null)
            {
                return Result.Failure<SegmentPreview>(MarketingIntelErrors.NotFound);
            }

            json = segment.RuleJson;
        }

        IReadOnlyList<CustomerEvent> events = await store.ListEventsAsync(200, cancellationToken);
        IReadOnlyList<CustomerScore> scores = await store.ListAllScoresAsync(cancellationToken);
        IReadOnlyList<CustomerRfm> rfm = await store.ListRfmAsync(cancellationToken);
        (IReadOnlyDictionary<Guid, int> byCustomer, IReadOnlyDictionary<Guid, int> byUser) =
            await SegmentAudience.LoadOrderCountsAsync(orderStats, events, rfm, json, cancellationToken);
        return SegmentRuleEvaluator.Evaluate(json, events, scores, clock.UtcNow, rfm, byCustomer, byUser);
    }
}

public sealed record MaterializeSegmentCommand(Guid SegmentId) : ICommand<int>;

internal sealed class MaterializeSegmentCommandHandler(
    IMarketingIntelRepository store,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock,
    IOrderStatsClient orderStats)
    : ICommandHandler<MaterializeSegmentCommand, int>
{
    public async Task<Result<int>> Handle(MaterializeSegmentCommand request, CancellationToken cancellationToken)
    {
        SegmentDefinition? segment = await store.GetSegmentAsync(request.SegmentId, cancellationToken);
        if (segment is null)
        {
            return Result.Failure<int>(MarketingIntelErrors.NotFound);
        }

        IReadOnlyList<CustomerEvent> events = await store.ListEventsAsync(200, cancellationToken);
        IReadOnlyList<CustomerScore> scores = await store.ListAllScoresAsync(cancellationToken);
        IReadOnlyList<CustomerRfm> rfm = await store.ListRfmAsync(cancellationToken);
        (IReadOnlyDictionary<Guid, int> byCustomer, IReadOnlyDictionary<Guid, int> byUser) =
            await SegmentAudience.LoadOrderCountsAsync(orderStats, events, rfm, segment.RuleJson, cancellationToken);
        SegmentPreview preview = SegmentRuleEvaluator.Evaluate(
            segment.RuleJson,
            events,
            scores,
            clock.UtcNow,
            rfm,
            byCustomer,
            byUser);
        int added = 0;
        DateTime now = clock.UtcNow;
        foreach (Guid userId in preview.UserIds)
        {
            if (await store.MembershipExistsAsync(request.SegmentId, userId, cancellationToken))
            {
                continue;
            }

            Result<SegmentMembership> membership = SegmentMembership.Add(request.SegmentId, userId, now);
            if (membership.IsFailure)
            {
                continue;
            }

            store.AddMembership(membership.Value);
            added++;
        }

        store.AddAudit(IntelAuditLog.Record(null, "segment.materialize", request.SegmentId.ToString("D"), now));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return added;
    }
}

internal static class SegmentAudience
{
    public static async Task<(IReadOnlyDictionary<Guid, int> ByCustomer, IReadOnlyDictionary<Guid, int> ByUser)>
        LoadOrderCountsAsync(
            IOrderStatsClient orderStats,
            IReadOnlyList<CustomerEvent> events,
            IReadOnlyList<CustomerRfm> rfm,
            string ruleJson,
            CancellationToken cancellationToken)
    {
        int days = SegmentRuleEvaluator.ExtractOrderCountDays(ruleJson);
        Guid[] customerIds =
        [
            .. events.Where(item => item.CustomerId is Guid).Select(item => item.CustomerId!.Value),
            .. rfm.Select(item => item.CustomerId)
        ];
        IReadOnlyList<IntelOrderCountDto> rows = await orderStats.CountAsync(customerIds, days, cancellationToken);
        var byCustomer = rows
            .GroupBy(item => item.CustomerId)
            .ToDictionary(group => group.Key, group => group.First().Count);
        var byUser = new Dictionary<Guid, int>();
        foreach (CustomerRfm item in rfm)
        {
            if (item.UserId is Guid user && byCustomer.TryGetValue(item.CustomerId, out int count))
            {
                byUser[user] = count;
            }
        }

        foreach (CustomerEvent item in events)
        {
            if (item.UserId is Guid user
                && item.CustomerId is Guid customer
                && byCustomer.TryGetValue(customer, out int count))
            {
                byUser[user] = count;
            }
        }

        return (byCustomer, byUser);
    }
}
