using OrderPro.Modules.MarketingIntel.Domain.Journeys;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Journeys.Commands.CreateJourney;

internal sealed class CreateJourneyCommandHandler(
    IJourneyDefinitionCommandRepository journeyDefinitionCommands,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<CreateJourneyCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateJourneyCommand request, CancellationToken cancellationToken)
    {
        Result<JourneyDefinition> created = JourneyDefinition.Create(request.Name, request.DefinitionJson, clock.UtcNow);
        if (created.IsFailure)
        {
            return Result.Failure<Guid>(created.Error);
        }

        journeyDefinitionCommands.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.Id;
    }
}
