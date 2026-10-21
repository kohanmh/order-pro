using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.ContentDrafts.Commands.Approve;

internal sealed class ApproveContentDraftCommandHandler(
    IMarketingIntelRepository store,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock)
    : ICommandHandler<ApproveContentDraftCommand>
{
    public async Task<Result> Handle(ApproveContentDraftCommand request, CancellationToken cancellationToken)
    {
        ContentDraft? draft = await store.GetDraftAsync(request.Id, cancellationToken);
        if (draft is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        Result approved = draft.Approve(request.ApproverId, clock.UtcNow);
        if (approved.IsFailure)
        {
            return approved;
        }

        store.AddAudit(IntelAuditLog.Record(request.ApproverId, "content.approve", request.Id.ToString("D"), clock.UtcNow));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
