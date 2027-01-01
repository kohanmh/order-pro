using OrderPro.Modules.MarketingIntel.Domain.Experiments;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Experiments.Commands;

public sealed record CreateExperimentCommand(string Name, string? Hypothesis) : ICommand<Guid>;

internal sealed class CreateExperimentCommandHandler(IExperimentDefinitionCommandRepository experimentDefinitionCommands, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ICommandHandler<CreateExperimentCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateExperimentCommand request, CancellationToken cancellationToken)
    {
        Result<ExperimentDefinition> created = ExperimentDefinition.Create(request.Name, request.Hypothesis, clock.UtcNow);
        if (created.IsFailure)
        {
            return Result.Failure<Guid>(created.Error);
        }

        experimentDefinitionCommands.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.Id;
    }
}

public sealed record TransitionExperimentCommand(Guid Id, string Action) : ICommand;

internal sealed class TransitionExperimentCommandHandler(IExperimentDefinitionCommandRepository experimentDefinitionCommands, IUnitOfWork unitOfWork)
    : ICommandHandler<TransitionExperimentCommand>
{
    public async Task<Result> Handle(TransitionExperimentCommand request, CancellationToken cancellationToken)
    {
        ExperimentDefinition? experiment = await experimentDefinitionCommands.GetByIdAsync(request.Id, cancellationToken);
        if (experiment is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        Result moved = experiment.Transition(request.Action);
        if (moved.IsFailure)
        {
            return moved;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
