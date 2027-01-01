using OrderPro.Modules.MarketingIntel.Domain.Journeys;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Journeys.Commands.DeleteJourney;

internal sealed class DeleteJourneyCommandHandler(IJourneyDefinitionCommandRepository journeyDefinitionCommands, IUnitOfWork unitOfWork)
    : ICommandHandler<DeleteJourneyCommand>
{
    public async Task<Result> Handle(DeleteJourneyCommand request, CancellationToken cancellationToken)
    {
        JourneyDefinition? journey = await journeyDefinitionCommands.GetByIdAsync(request.Id, cancellationToken);
        if (journey is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        journeyDefinitionCommands.Delete(journey);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
