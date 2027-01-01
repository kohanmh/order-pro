using OrderPro.Modules.MarketingIntel.Domain.Experiments;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Experiments.Commands.Update;

internal sealed class UpdateExperimentCommandHandler(IExperimentDefinitionCommandRepository experimentDefinitionCommands, IUnitOfWork unitOfWork)
    : ICommandHandler<UpdateExperimentCommand>
{
    public async Task<Result> Handle(UpdateExperimentCommand request, CancellationToken cancellationToken)
    {
        ExperimentDefinition? experiment = await experimentDefinitionCommands.GetByIdAsync(request.Id, cancellationToken);
        if (experiment is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        Result updated = experiment.Update(
            request.Name,
            request.Hypothesis,
            request.CampaignId,
            request.PrimaryMetric,
            request.GuardrailMetric);
        if (updated.IsFailure)
        {
            return updated;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
