using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Application.Abstractions.Data;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Briefings.Commands.DeleteBriefing;

internal sealed class DeleteBriefingCommandHandler(IDailySalesBriefingCommandRepository briefings, IUnitOfWork unitOfWork)
    : ICommandHandler<DeleteBriefingCommand>
{
    public async Task<Result> Handle(DeleteBriefingCommand request, CancellationToken cancellationToken)
    {
        DailySalesBriefing? briefing = await briefings.GetByIdAsync(request.Id, cancellationToken);
        if (briefing is null)
        {
            return Result.Failure(SalesAiErrors.NotFound);
        }

        briefings.Delete(briefing);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
