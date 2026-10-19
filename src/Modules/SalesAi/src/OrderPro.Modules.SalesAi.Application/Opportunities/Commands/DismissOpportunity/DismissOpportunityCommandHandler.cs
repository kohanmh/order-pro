using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Application.Abstractions.Data;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Opportunities.Commands.DismissOpportunity;

internal sealed class DismissOpportunityCommandHandler(ISalesAiRepository store, IUnitOfWork unitOfWork)
    : ICommandHandler<DismissOpportunityCommand>
{
    public async Task<Result> Handle(DismissOpportunityCommand request, CancellationToken cancellationToken)
    {
        SalesOpportunity? opportunity = await store.GetOpportunityAsync(request.Id, cancellationToken);
        if (opportunity is null)
        {
            return Result.Failure(SalesAiErrors.NotFound);
        }

        Result changed = opportunity.Dismiss();
        if (changed.IsFailure)
        {
            return changed;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
