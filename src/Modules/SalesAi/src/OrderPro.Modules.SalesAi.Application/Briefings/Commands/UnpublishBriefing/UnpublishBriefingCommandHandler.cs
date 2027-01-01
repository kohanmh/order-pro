using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Application.Abstractions.Data;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Briefings.Commands.UnpublishBriefing;

internal sealed class UnpublishBriefingCommandHandler(IDailySalesBriefingCommandRepository briefings, IUnitOfWork unitOfWork)
    : ICommandHandler<UnpublishBriefingCommand>
{
    public async Task<Result> Handle(UnpublishBriefingCommand request, CancellationToken cancellationToken)
    {
        DailySalesBriefing? briefing = await briefings.GetByIdAsync(request.Id, cancellationToken);
        if (briefing is null)
        {
            return Result.Failure(SalesAiErrors.NotFound);
        }

        briefing.Unpublish();
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
