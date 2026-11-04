using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Ordering;

namespace OrderPro.Modules.MarketingIntel.Application.Segments.Commands.MaterializeSegment;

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
