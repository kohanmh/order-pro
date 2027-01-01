using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Application.Abstractions.Data;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Briefings.Commands.PublishBriefing;

internal sealed class PublishBriefingCommandHandler(IDailySalesBriefingCommandRepository briefings, IUnitOfWork unitOfWork)
    : ICommandHandler<PublishBriefingCommand>
{
    public async Task<Result> Handle(PublishBriefingCommand request, CancellationToken cancellationToken)
    {
        DailySalesBriefing? briefing = await briefings.GetByIdAsync(request.Id, cancellationToken);
        if (briefing is null)
        {
            return Result.Failure(SalesAiErrors.NotFound);
        }

        briefing.Publish();
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
