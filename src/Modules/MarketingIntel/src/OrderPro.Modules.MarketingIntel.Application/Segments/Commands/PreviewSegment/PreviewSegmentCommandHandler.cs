using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Ordering;

namespace OrderPro.Modules.MarketingIntel.Application.Segments.Commands.PreviewSegment;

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
