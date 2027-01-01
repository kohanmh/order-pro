using OrderPro.Modules.MarketingIntel.Domain.Journeys;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.JourneyRuns.Commands.UpdateJourneyRun;

internal sealed class UpdateJourneyRunCommandHandler(
    IJourneyRunCommandRepository journeyRunCommands,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<UpdateJourneyRunCommand>
{
    public async Task<Result> Handle(UpdateJourneyRunCommand request, CancellationToken cancellationToken)
    {
        JourneyRun? run = await journeyRunCommands.GetByIdAsync(request.Id, cancellationToken);
        if (run is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        Result updated = run.Update(
            request.Step,
            request.WaitUntilUtc,
            request.ContextJson,
            request.CustomerId,
            clock.UtcNow);
        if (updated.IsFailure)
        {
            return updated;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
