using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.ContentDrafts.Commands.Add;

internal sealed class CreateContentDraftCommandHandler(
    IMarketingIntelRepository store,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock)
    : ICommandHandler<CreateContentDraftCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateContentDraftCommand request, CancellationToken cancellationToken)
    {
        if (await store.GetCampaignAsync(request.CampaignId, cancellationToken) is null)
        {
            return Result.Failure<Guid>(MarketingIntelErrors.NotFound);
        }

        Result<ContentDraft> created = ContentDraft.Create(
            request.CampaignId,
            request.Title,
            request.Body,
            clock.UtcNow,
            request.CreatedBy);
        if (created.IsFailure)
        {
            return Result.Failure<Guid>(created.Error);
        }

        store.AddContentDraft(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.Id;
    }
}
