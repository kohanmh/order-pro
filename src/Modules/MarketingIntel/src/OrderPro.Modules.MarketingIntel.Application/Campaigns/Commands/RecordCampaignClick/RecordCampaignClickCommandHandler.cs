using OrderPro.Modules.MarketingIntel.Domain.CustomerEvents;
using OrderPro.Modules.MarketingIntel.Domain.Campaigns;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;

namespace OrderPro.Modules.MarketingIntel.Application.Campaigns.Commands.RecordCampaignClick;

internal sealed class RecordCampaignClickCommandHandler(
    IIntelCampaignCommandRepository intelCampaignCommands,
    ICustomerEventCommandRepository customerEventCommands,
    ICampaignExecutionCommandRepository campaignExecutionCommands,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock)
    : ICommandHandler<RecordCampaignClickCommand, Guid>
{
    public async Task<Result<Guid>> Handle(RecordCampaignClickCommand request, CancellationToken cancellationToken)
    {
        if (await intelCampaignCommands.GetByIdAsync(request.CampaignId, cancellationToken) is null)
        {
            return Result.Failure<Guid>(MarketingIntelErrors.NotFound);
        }

        var tracked = CustomerEvent.Track(
            "campaign_clicked",
            null,
            request.UserId,
            $$"""{"campaignId":"{{request.CampaignId:D}}","executionId":"{{request.ExecutionId:D}}"}""",
            clock.UtcNow);
        customerEventCommands.Add(tracked);
        if (request.ExecutionId is Guid executionId)
        {
            CampaignExecution? execution = await campaignExecutionCommands.GetByIdAsync(executionId, cancellationToken);
            execution?.Convert(clock.UtcNow);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return tracked.Id;
    }
}
