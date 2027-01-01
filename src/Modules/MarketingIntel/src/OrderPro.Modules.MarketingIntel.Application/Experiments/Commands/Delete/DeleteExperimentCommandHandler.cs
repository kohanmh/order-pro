using OrderPro.Modules.MarketingIntel.Domain.Experiments;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Experiments.Commands.Delete;

internal sealed class DeleteExperimentCommandHandler(IExperimentDefinitionCommandRepository experimentDefinitionCommands, IUnitOfWork unitOfWork)
    : ICommandHandler<DeleteExperimentCommand>
{
    public async Task<Result> Handle(DeleteExperimentCommand request, CancellationToken cancellationToken)
    {
        ExperimentDefinition? experiment = await experimentDefinitionCommands.GetByIdAsync(request.Id, cancellationToken);
        if (experiment is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        experimentDefinitionCommands.Delete(experiment);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
