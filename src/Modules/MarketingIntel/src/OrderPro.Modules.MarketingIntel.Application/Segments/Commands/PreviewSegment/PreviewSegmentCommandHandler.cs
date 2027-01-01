using OrderPro.Modules.MarketingIntel.Domain.Rfm;
using OrderPro.Modules.MarketingIntel.Domain.Scores;
using OrderPro.Modules.MarketingIntel.Domain.CustomerEvents;
using OrderPro.Modules.MarketingIntel.Domain.Segments;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Ordering;

namespace OrderPro.Modules.MarketingIntel.Application.Segments.Commands.PreviewSegment;

internal sealed class PreviewSegmentCommandHandler(
    ISegmentDefinitionCommandRepository segmentDefinitionCommands,
    ICustomerEventCommandRepository customerEventCommands,
    ICustomerScoreCommandRepository customerScoreCommands,
    ICustomerRfmCommandRepository customerRfmCommands,
    IDateTimeProvider clock,
    IOrderStatsClient orderStats)
    : ICommandHandler<PreviewSegmentCommand, SegmentPreview>
{
    public async Task<Result<SegmentPreview>> Handle(PreviewSegmentCommand request, CancellationToken cancellationToken)
    {
        string json = request.RuleJson ?? "{}";
        if (request.SegmentId is Guid id)
        {
            SegmentDefinition? segment = await segmentDefinitionCommands.GetByIdAsync(id, cancellationToken);
            if (segment is null)
            {
                return Result.Failure<SegmentPreview>(MarketingIntelErrors.NotFound);
            }

            json = segment.RuleJson;
        }

        IReadOnlyList<CustomerEvent> events = await customerEventCommands.ListEventsAsync(200, cancellationToken);
        IReadOnlyList<CustomerScore> scores = await customerScoreCommands.ListAllScoresAsync(cancellationToken);
        IReadOnlyList<CustomerRfm> rfm = await customerRfmCommands.ListRfmAsync(cancellationToken);
        (IReadOnlyDictionary<Guid, int> byCustomer, IReadOnlyDictionary<Guid, int> byUser) =
            await SegmentAudience.LoadOrderCountsAsync(orderStats, events, rfm, json, cancellationToken);
        return SegmentRuleEvaluator.Evaluate(json, events, scores, clock.UtcNow, rfm, byCustomer, byUser);
    }
}
