using OrderPro.Modules.MarketingIntel.Domain.Campaigns;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.ContentDrafts.Commands.Update;

internal sealed class UpdateContentDraftCommandHandler(IContentDraftCommandRepository contentDraftCommands, IIntelCampaignCommandRepository intelCampaignCommands, IUnitOfWork unitOfWork)
    : ICommandHandler<UpdateContentDraftCommand>
{
    public async Task<Result> Handle(UpdateContentDraftCommand request, CancellationToken cancellationToken)
    {
        ContentDraft? draft = await contentDraftCommands.GetByIdAsync(request.Id, cancellationToken);
        if (draft is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        if (await intelCampaignCommands.GetByIdAsync(request.CampaignId, cancellationToken) is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        Result updated = draft.Update(request.CampaignId, request.Title, request.Body, request.PolicyFlagsJson);
        if (updated.IsFailure)
        {
            return updated;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
