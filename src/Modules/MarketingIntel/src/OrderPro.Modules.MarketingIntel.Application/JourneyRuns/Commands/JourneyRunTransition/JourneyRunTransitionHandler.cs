using OrderPro.Modules.MarketingIntel.Domain.Journeys;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;

namespace OrderPro.Modules.MarketingIntel.Application.JourneyRuns.Commands.JourneyRunTransition;

internal sealed class JourneyRunTransitionHandler(IJourneyRunCommandRepository journeyRunCommands, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ICommandHandler<AdvanceJourneyRunCommand>,
      ICommandHandler<CompleteJourneyRunCommand>,
      ICommandHandler<CancelJourneyRunCommand>
{
    public async Task<Result> Handle(AdvanceJourneyRunCommand request, CancellationToken cancellationToken)
    {
        JourneyRun? run = await journeyRunCommands.GetByIdAsync(request.Id, cancellationToken);
        if (run is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        Result moved = run.Advance(request.Step, clock.UtcNow);
        if (moved.IsFailure)
        {
            return moved;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    public Task<Result> Handle(CompleteJourneyRunCommand request, CancellationToken cancellationToken) =>
        Finish(request.Id, run => run.Complete(clock.UtcNow), cancellationToken);

    public Task<Result> Handle(CancelJourneyRunCommand request, CancellationToken cancellationToken) =>
        Finish(request.Id, run => run.Cancel(clock.UtcNow), cancellationToken);

    private async Task<Result> Finish(Guid id, Func<JourneyRun, Result> change, CancellationToken cancellationToken)
    {
        JourneyRun? run = await journeyRunCommands.GetByIdAsync(id, cancellationToken);
        if (run is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        Result moved = change(run);
        if (moved.IsFailure)
        {
            return moved;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
