using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Experiments.Commands.Delete;

internal sealed class DeleteExperimentCommandHandler(IMarketingIntelRepository store, IUnitOfWork unitOfWork)
    : ICommandHandler<DeleteExperimentCommand>
{
    public async Task<Result> Handle(DeleteExperimentCommand request, CancellationToken cancellationToken)
    {
        ExperimentDefinition? experiment = await store.GetExperimentAsync(request.Id, cancellationToken);
        if (experiment is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        store.RemoveExperiment(experiment);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
