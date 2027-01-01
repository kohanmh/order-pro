using OrderPro.Modules.MarketingIntel.Domain.Campaigns;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;

namespace OrderPro.Modules.MarketingIntel.Application.Campaigns.Commands.Create;

internal sealed class CreateIntelCampaignCommandHandler(IIntelCampaignCommandRepository intelCampaignCommands, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ICommandHandler<CreateIntelCampaignCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateIntelCampaignCommand request, CancellationToken cancellationToken)
    {
        Result<IntelCampaign> created = IntelCampaign.Create(
            request.Title,
            request.Objective,
            request.Channel,
            request.SegmentId,
            request.ControlRate,
            request.VariantBRate,
            request.FrequencyCapCount,
            request.FrequencyCapHours,
            request.MessageTitle,
            request.MessageBody,
            request.VariantBTitle,
            request.VariantBBody,
            request.CreatedBy,
            clock.UtcNow,
            request.BudgetLimit,
            request.CostPerMessage,
            request.MinChurnScore,
            request.MinPropensityScore,
            request.RequireInStockProductId,
            request.Hypothesis,
            request.ScheduledAtUtc,
            request.KpiName,
            request.ConversionWindowDays,
            request.ScenarioType);
        if (created.IsFailure)
        {
            return Result.Failure<Guid>(created.Error);
        }

        intelCampaignCommands.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.Id;
    }
}
