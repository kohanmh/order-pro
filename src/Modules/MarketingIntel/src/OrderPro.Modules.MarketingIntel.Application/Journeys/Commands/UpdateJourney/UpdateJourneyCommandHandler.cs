using OrderPro.Modules.MarketingIntel.Domain.Journeys;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Journeys.Commands.UpdateJourney;

internal sealed class UpdateJourneyCommandHandler(IJourneyDefinitionCommandRepository journeyDefinitionCommands, IUnitOfWork unitOfWork)
    : ICommandHandler<UpdateJourneyCommand>
{
    public async Task<Result> Handle(UpdateJourneyCommand request, CancellationToken cancellationToken)
    {
        JourneyDefinition? journey = await journeyDefinitionCommands.GetByIdAsync(request.Id, cancellationToken);
        if (journey is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        Result updated = journey.Update(request.Name, request.DefinitionJson, request.IsActive);
        if (updated.IsFailure)
        {
            return updated;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
