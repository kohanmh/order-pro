using OrderPro.Modules.MarketingIntel.Domain.Campaigns;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;

namespace OrderPro.Modules.MarketingIntel.Application.Campaigns.Commands.Update;

internal sealed class UpdateIntelCampaignCommandHandler(
    IIntelCampaignCommandRepository intelCampaignCommands,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock)
    : ICommandHandler<UpdateIntelCampaignCommand>
{
    public async Task<Result> Handle(UpdateIntelCampaignCommand request, CancellationToken cancellationToken)
    {
        IntelCampaign? campaign = await intelCampaignCommands.GetByIdAsync(request.Id, cancellationToken);
        if (campaign is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        Result updated = campaign.UpdateDraft(
            request.Title,
            request.Objective,
            request.SegmentId,
            request.ControlRate,
            request.VariantBRate,
            request.FrequencyCapCount,
            request.FrequencyCapHours,
            request.MessageTitle,
            request.MessageBody,
            request.VariantBTitle,
            request.VariantBBody,
            request.LandingPath,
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
        if (updated.IsFailure)
        {
            return updated;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
