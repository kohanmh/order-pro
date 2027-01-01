using OrderPro.Modules.MarketingIntel.Domain.Audit;
using OrderPro.Modules.MarketingIntel.Domain.Rfm;
using OrderPro.Modules.MarketingIntel.Domain.Scores;
using OrderPro.Modules.MarketingIntel.Domain.CustomerEvents;
using OrderPro.Modules.MarketingIntel.Domain.Segments;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Ordering;

namespace OrderPro.Modules.MarketingIntel.Application.Segments.Commands.MaterializeSegment;

internal sealed class MaterializeSegmentCommandHandler(
    ISegmentDefinitionCommandRepository segmentDefinitionCommands,
    ICustomerEventCommandRepository customerEventCommands,
    ICustomerScoreCommandRepository customerScoreCommands,
    ICustomerRfmCommandRepository customerRfmCommands,
    ISegmentMembershipCommandRepository segmentMembershipCommands,
    IIntelAuditLogCommandRepository intelAuditLogCommands,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock,
    IOrderStatsClient orderStats)
    : ICommandHandler<MaterializeSegmentCommand, int>
{
    public async Task<Result<int>> Handle(MaterializeSegmentCommand request, CancellationToken cancellationToken)
    {
        SegmentDefinition? segment = await segmentDefinitionCommands.GetByIdAsync(request.SegmentId, cancellationToken);
        if (segment is null)
        {
            return Result.Failure<int>(MarketingIntelErrors.NotFound);
        }

        IReadOnlyList<CustomerEvent> events = await customerEventCommands.ListEventsAsync(200, cancellationToken);
        IReadOnlyList<CustomerScore> scores = await customerScoreCommands.ListAllScoresAsync(cancellationToken);
        IReadOnlyList<CustomerRfm> rfm = await customerRfmCommands.ListRfmAsync(cancellationToken);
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
            if (await segmentMembershipCommands.MembershipExistsAsync(request.SegmentId, userId, cancellationToken))
            {
                continue;
            }

            Result<SegmentMembership> membership = SegmentMembership.Add(request.SegmentId, userId, now);
            if (membership.IsFailure)
            {
                continue;
            }

            segmentMembershipCommands.Add(membership.Value);
            added++;
        }

        intelAuditLogCommands.Add(IntelAuditLog.Record(null, "segment.materialize", request.SegmentId.ToString("D"), now));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return added;
    }
}
