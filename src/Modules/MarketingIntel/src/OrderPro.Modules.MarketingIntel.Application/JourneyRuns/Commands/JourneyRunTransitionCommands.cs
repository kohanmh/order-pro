using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.JourneyRuns.Commands;

public sealed record AdvanceJourneyRunCommand(Guid Id, string? Step) : ICommand;
public sealed record CompleteJourneyRunCommand(Guid Id) : ICommand;
public sealed record CancelJourneyRunCommand(Guid Id) : ICommand;

internal sealed class JourneyRunTransitionHandler(IMarketingIntelRepository store, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ICommandHandler<AdvanceJourneyRunCommand>,
      ICommandHandler<CompleteJourneyRunCommand>,
      ICommandHandler<CancelJourneyRunCommand>
{
    public async Task<Result> Handle(AdvanceJourneyRunCommand request, CancellationToken cancellationToken)
    {
        JourneyRun? run = await store.GetJourneyRunAsync(request.Id, cancellationToken);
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
        JourneyRun? run = await store.GetJourneyRunAsync(id, cancellationToken);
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
