using OrderPro.Modules.MarketingIntel.Domain.Journeys;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.JourneyRuns.Commands.CreateJourneyRun;

internal sealed class CreateJourneyRunCommandHandler(
    IJourneyDefinitionCommandRepository journeyDefinitionCommands,
    IJourneyRunCommandRepository journeyRunCommands,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<CreateJourneyRunCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateJourneyRunCommand request, CancellationToken cancellationToken)
    {
        if (await journeyDefinitionCommands.GetByIdAsync(request.JourneyId, cancellationToken) is null)
        {
            return Result.Failure<Guid>(MarketingIntelErrors.NotFound);
        }

        Result<JourneyRun> created = JourneyRun.Start(
            request.JourneyId,
            request.UserId,
            clock.UtcNow,
            request.CustomerId,
            request.ContextJson,
            request.WaitUntilUtc);
        if (created.IsFailure)
        {
            return Result.Failure<Guid>(created.Error);
        }

        journeyRunCommands.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.Id;
    }
}
