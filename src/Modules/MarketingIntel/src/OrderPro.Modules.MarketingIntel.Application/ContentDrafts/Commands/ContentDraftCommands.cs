using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.ContentDrafts.Commands;

public sealed record CreateContentDraftCommand(Guid CampaignId, string Title, string? Body) : ICommand<Guid>;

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

        Result<ContentDraft> created = ContentDraft.Create(request.CampaignId, request.Title, request.Body, clock.UtcNow);
        if (created.IsFailure)
        {
            return Result.Failure<Guid>(created.Error);
        }

        store.AddContentDraft(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.Id;
    }
}

public sealed record ApproveContentDraftCommand(Guid Id, Guid ApproverId) : ICommand;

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
