using OrderPro.Modules.MarketingIntel.Domain.Journeys;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.JourneyRuns.Commands.DeleteJourneyRun;

internal sealed class DeleteJourneyRunCommandHandler(IJourneyRunCommandRepository journeyRunCommands, IUnitOfWork unitOfWork)
    : ICommandHandler<DeleteJourneyRunCommand>
{
    public async Task<Result> Handle(DeleteJourneyRunCommand request, CancellationToken cancellationToken)
    {
        JourneyRun? run = await journeyRunCommands.GetByIdAsync(request.Id, cancellationToken);
        if (run is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        journeyRunCommands.Delete(run);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
