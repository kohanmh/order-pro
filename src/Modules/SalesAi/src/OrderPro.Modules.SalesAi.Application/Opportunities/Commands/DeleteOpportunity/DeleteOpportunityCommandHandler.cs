using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Application.Abstractions.Data;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Opportunities.Commands.DeleteOpportunity;

internal sealed class DeleteOpportunityCommandHandler(ISalesOpportunityCommandRepository opportunities, IUnitOfWork unitOfWork)
    : ICommandHandler<DeleteOpportunityCommand>
{
    public async Task<Result> Handle(DeleteOpportunityCommand request, CancellationToken cancellationToken)
    {
        SalesOpportunity? opportunity = await opportunities.GetByIdAsync(request.Id, cancellationToken);
        if (opportunity is null)
        {
            return Result.Failure(SalesAiErrors.NotFound);
        }

        opportunities.Delete(opportunity);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
