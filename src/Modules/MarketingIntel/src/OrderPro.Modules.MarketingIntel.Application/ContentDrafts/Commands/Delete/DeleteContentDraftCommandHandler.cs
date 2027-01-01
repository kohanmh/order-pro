using OrderPro.Modules.MarketingIntel.Domain.Campaigns;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.ContentDrafts.Commands.Delete;

internal sealed class DeleteContentDraftCommandHandler(IContentDraftCommandRepository contentDraftCommands, IUnitOfWork unitOfWork)
    : ICommandHandler<DeleteContentDraftCommand>
{
    public async Task<Result> Handle(DeleteContentDraftCommand request, CancellationToken cancellationToken)
    {
        ContentDraft? draft = await contentDraftCommands.GetByIdAsync(request.Id, cancellationToken);
        if (draft is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        contentDraftCommands.Delete(draft);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
